using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlAreaPriceReportQueryTests
{
    [Fact]
    public async Task Averages_price_per_square_metre_over_listings_with_a_plausible_area()
    {
        string database = Guid.NewGuid().ToString();
        await using (PlatformDbContext context = Create(database))
        {
            // 1,000 + 1,500 + 1,000 per square metre; the listing without an area and the one
            // with 5 m² count towards the group but not towards the price per square metre.
            Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Sell, 100_000m, 100m, AreaUnit.SquareMeter);
            Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Sell, 300_000m, 200m, AreaUnit.SquareMeter);
            Add(context, SyrianGovernorate.Damascus, "المالكي", TransactionIntent.Sell, 1_000_000m, 1m, AreaUnit.Dunum);
            Add(context, SyrianGovernorate.Damascus, "المالكي", TransactionIntent.Sell, 90_000m, null, null);
            Add(context, SyrianGovernorate.Damascus, "المالكي", TransactionIntent.Sell, 50_000m, 5m, AreaUnit.SquareMeter);
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        AreaPriceReportEntry entry = Assert.Single(await new PostgreSqlAreaPriceReportQuery(reader).GetGovernorateReportAsync());

        Assert.Equal(("Damascus", "Sell", "Apartment", "USD"), (entry.Area, entry.TransactionIntent, entry.PropertyCategory, entry.Currency));
        Assert.Equal(5, entry.ListingCount);
        Assert.Equal(3, entry.AreaListingCount);
        Assert.Equal(1166.67m, entry.AveragePricePerSquareMeter);
        Assert.Equal(1000m, entry.MedianPricePerSquareMeter);
        Assert.Equal(308_000m, entry.AveragePrice);
        Assert.Equal(100_000m, entry.MedianPrice);
        Assert.Equal((50_000m, 1_000_000m), (entry.MinPrice, entry.MaxPrice));
    }

    [Fact]
    public async Task One_mistyped_price_moves_the_average_but_not_the_median()
    {
        string database = Guid.NewGuid().ToString();
        await using (PlatformDbContext context = Create(database))
        {
            // Four flats at about 1,000 per square metre, and one whose price has two zeros too many.
            foreach (decimal price in new[] { 95_000m, 100_000m, 105_000m, 110_000m, 10_000_000m })
                Add(context, SyrianGovernorate.Latakia, "الزراعة", TransactionIntent.Sell, price, 100m, AreaUnit.SquareMeter);
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        AreaPriceReportEntry entry = Assert.Single(await new PostgreSqlAreaPriceReportQuery(reader).GetGovernorateReportAsync());

        Assert.Equal((2_082_000m, 105_000m), (entry.AveragePrice, entry.MedianPrice));
        Assert.Equal((20_820m, 1_050m), (entry.AveragePricePerSquareMeter, entry.MedianPricePerSquareMeter));
    }

    [Theory]
    [InlineData(new[] { 7.0 }, 7.0)]
    [InlineData(new[] { 1.0, 2.0, 9.0 }, 2.0)]
    [InlineData(new[] { 1.0, 2.0, 4.0, 100.0 }, 3.0)]
    [InlineData(new[] { 1.0, 2.0 }, 1.5)]
    public void The_median_is_the_middle_value_or_the_mean_of_the_two_middle_values(double[] sorted, double expected) =>
        Assert.Equal((decimal)expected, PostgreSqlAreaPriceReportQuery.Median([.. sorted.Select(value => (decimal)value)]));

    [Fact]
    public async Task Leaves_price_per_square_metre_out_when_too_few_listings_state_an_area()
    {
        string database = Guid.NewGuid().ToString();
        await using (PlatformDbContext context = Create(database))
        {
            Add(context, SyrianGovernorate.Aleppo, "الجميلية", TransactionIntent.Rent, 300m, 100m, AreaUnit.SquareMeter, RentPeriod.Month);
            Add(context, SyrianGovernorate.Aleppo, "الجميلية", TransactionIntent.Rent, 4_800m, 120m, AreaUnit.SquareMeter, RentPeriod.Year);
            Add(context, SyrianGovernorate.Aleppo, "الجميلية", TransactionIntent.Rent, 20m, null, null, RentPeriod.Day);
            // It does not say what it is paid for, so it is in no figure (ADR-0224).
            Add(context, SyrianGovernorate.Aleppo, "الجميلية", TransactionIntent.Rent, 90m, 100m, AreaUnit.SquareMeter);
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        var query = new PostgreSqlAreaPriceReportQuery(reader);
        AreaPriceReportEntry governorate = Assert.Single(await query.GetGovernorateReportAsync());
        AreaPriceReportEntry district = Assert.Single(await query.GetDistrictReportAsync(SyrianGovernorate.Aleppo));

        Assert.Equal(3, governorate.ListingCount);
        Assert.Equal(2, governorate.AreaListingCount);
        Assert.Null(governorate.AveragePricePerSquareMeter);
        Assert.Null(governorate.MedianPricePerSquareMeter);
        Assert.Equal((300m, 400m, 600m), (governorate.MinPrice, governorate.MedianPrice, governorate.MaxPrice));
        Assert.Equal(("الجميلية", "Rent"), (district.Area, district.TransactionIntent));
        Assert.Null(district.AveragePricePerSquareMeter);
    }

    [Fact]
    public async Task District_report_counts_all_spellings_of_a_district_together_under_the_most_common_one()
    {
        string database = Guid.NewGuid().ToString();
        await using (PlatformDbContext context = Create(database))
        {
            foreach (string district in new[] { "حي المزة", "المزه", "المزه", "المزة فيلات" })
                Add(context, SyrianGovernorate.Damascus, district, TransactionIntent.Sell, 90_000m, 100m, AreaUnit.SquareMeter);
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        AreaPriceReportEntry entry = Assert.Single(
            await new PostgreSqlAreaPriceReportQuery(reader).GetDistrictReportAsync(SyrianGovernorate.Damascus));

        Assert.Equal(("المزه", 3), (entry.Area, entry.ListingCount));
    }

    [Fact]
    public async Task District_report_averages_price_per_square_metre_per_district()
    {
        string database = Guid.NewGuid().ToString();
        await using (PlatformDbContext context = Create(database))
        {
            foreach (decimal price in new[] { 60_000m, 80_000m, 100_000m })
                Add(context, SyrianGovernorate.Homs, "الإنشاءات", TransactionIntent.Sell, price, 100m, AreaUnit.SquareMeter);
            foreach (decimal price in new[] { 40_000m, 50_000m, 60_000m })
                Add(context, SyrianGovernorate.Homs, "الوعر", TransactionIntent.Sell, price, 100m, AreaUnit.SquareMeter);
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        IReadOnlyList<AreaPriceReportEntry> entries = await new PostgreSqlAreaPriceReportQuery(reader).GetDistrictReportAsync(SyrianGovernorate.Homs);

        Assert.Equal(
            [("الإنشاءات", (decimal?)800m, (decimal?)800m), ("الوعر", 500m, 500m)],
            entries.Select(entry => (entry.Area, entry.AveragePricePerSquareMeter, entry.MedianPricePerSquareMeter)));
    }

    [Fact]
    public void The_database_returns_one_short_row_per_listing_with_the_area_already_in_square_metres()
    {
        using var context = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql("Host=localhost;Database=diyarak_price_report_query_test").Options);
        var query = new PostgreSqlAreaPriceReportQuery(context);

        foreach (string sql in new[] { query.GovernorateRows().ToQueryString(), query.DistrictRows(SyrianGovernorate.Damascus).ToQueryString() })
        {
            // The grouping and the medians happen in memory (ADR-0095); the database filters,
            // converts the area and sends only the columns the report needs.
            Assert.DoesNotContain("GROUP BY", sql, StringComparison.Ordinal);
            Assert.Contains("p0.living_area_value * 1000.0", sql, StringComparison.Ordinal);
            Assert.Contains(">= 10.0", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("l.headline", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("p0.street", sql, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Prices_far_from_comparable_ones_are_found_by_district_and_otherwise_by_governorate()
    {
        var now = new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero);
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());

        // The median of the district is 1,000 per square metre, whatever its spelling, and that of the governorate 900.
        foreach ((string district, decimal price) in new[] { ("المزة", 90_000m), ("المزه", 100_000m), ("حي المزة", 110_000m) })
            Add(context, SyrianGovernorate.Damascus, district, TransactionIntent.Sell, price, 100m, AreaUnit.SquareMeter, at: now);
        Guid bait = Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Sell, 20_000m, 100m, AreaUnit.SquareMeter, at: now.AddDays(-1));
        Guid zeros = Add(context, SyrianGovernorate.Damascus, "كفرسوسة", TransactionIntent.Sell, 9_000_000m, 100m, AreaUnit.SquareMeter, at: now);
        // Not far enough, too old, without an area, and in a currency that nothing can be compared with.
        Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Sell, 370_000m, 100m, AreaUnit.SquareMeter, at: now);
        Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Sell, 1_000m, 100m, AreaUnit.SquareMeter, at: now.AddDays(-31));
        Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Sell, 1_000m, null, null, at: now);
        // Rents by the month: one by the year is a twelfth, and one by the day is left out.
        foreach (decimal rent in new[] { 300m, 300m, 300m })
            Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Rent, rent, 100m, AreaUnit.SquareMeter, RentPeriod.Month, now);
        Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Rent, 3_600m, 100m, AreaUnit.SquareMeter, RentPeriod.Year, now);
        Add(context, SyrianGovernorate.Damascus, "المزة", TransactionIntent.Rent, 60m, 100m, AreaUnit.SquareMeter, RentPeriod.Day, now);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        IReadOnlyList<UnusualPrice> found = await new PostgreSqlUnusualPriceQuery(context).ListAsync(now.AddDays(-30), 10);

        Assert.Equal([zeros, bait], found.Select(item => item.ListingId));
        Assert.Equal((90_000m, 1_000m, 7, (string?)null), (found[0].PricePerSquareMeter, found[0].MedianPricePerSquareMeter, found[0].ComparedListings, found[0].District));
        Assert.Equal((200m, 950m, 6, "المزة"), (found[1].PricePerSquareMeter, found[1].MedianPricePerSquareMeter, found[1].ComparedListings, found[1].District));
        Assert.Equal((20_000m, now.AddDays(-1)), (found[1].Price.Amount!.Value.Amount, found[1].Since));
        Assert.Equal(zeros, Assert.Single(await new PostgreSqlUnusualPriceQuery(context).ListAsync(now.AddDays(-30), 1)).ListingId);

        // One that a moderator accepted is gone, but still counts for the others (ADR-0272).
        var accepted = new MarketAcceptedPriceRecord { ListingId = zeros, TransactionIntent = (int)TransactionIntent.Sell, Currency = "USD", PricePerSquareMeter = 90_000m, AcceptedAt = now };
        context.MarketAcceptedPrices.Add(accepted);
        await context.SaveChangesAsync();
        UnusualPrice left = Assert.Single(await new PostgreSqlUnusualPriceQuery(context).ListAsync(now.AddDays(-30), 10));
        Assert.Equal((bait, 950m, 6), (left.ListingId, left.MedianPricePerSquareMeter, left.ComparedListings));

        // Another price, currency or offer has not been looked at.
        foreach ((decimal price, string currency, TransactionIntent intent) in new[]
            { (89_999.99m, "USD", TransactionIntent.Sell), (90_000m, "SYP", TransactionIntent.Sell), (90_000m, "USD", TransactionIntent.Rent) })
        {
            (accepted.PricePerSquareMeter, accepted.Currency, accepted.TransactionIntent) = (price, currency, (int)intent);
            await context.SaveChangesAsync();
            Assert.Equal([zeros, bait], (await new PostgreSqlUnusualPriceQuery(context).ListAsync(now.AddDays(-30), 10)).Select(item => item.ListingId));
        }
    }

    [Theory]
    [InlineData(400, 100, true)]
    [InlineData(399, 100, false)]
    [InlineData(25, 100, true)]
    [InlineData(26, 100, false)]
    [InlineData(5, 0, false)]
    public void Four_times_the_median_and_a_quarter_of_it_are_far_off(int price, int median, bool expected) =>
        Assert.Equal(expected, ListUnusualPricesUseCase.IsFarOff(price, median));

    private static Guid Add(
        PlatformDbContext context,
        SyrianGovernorate governorate,
        string district,
        TransactionIntent intent,
        decimal price,
        decimal? area,
        AreaUnit? unit,
        RentPeriod? period = null,
        DateTimeOffset? at = null)
    {
        Guid listingId = Guid.NewGuid();
        Guid propertyId = Guid.NewGuid();
        context.MarketProperties.Add(new MarketPropertyRecord
        {
            Id = propertyId,
            OwnerUserId = Guid.NewGuid(),
            Version = 1,
            Category = (int)PropertyCategory.Apartment,
            Governorate = (int)governorate,
            City = "مدينة",
            District = district,
            LivingAreaValue = area,
            LivingAreaUnit = (int?)unit,
        });
        context.MarketListings.Add(new MarketListingRecord
        {
            Id = listingId,
            PublisherUserId = Guid.NewGuid(),
            SubjectId = propertyId,
            SubjectType = MarketListingSubjectTypes.Property,
            Status = (int)ListingStatus.Published,
            Version = 1,
            TransactionIntent = (int)intent,
            PriceIsOnRequest = false,
            PriceAmount = price,
            PriceCurrency = "USD",
            PricePeriod = (int?)period,
            ConfirmedAt = at,
        });
        return listingId;
    }

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
