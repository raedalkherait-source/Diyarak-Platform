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
        Assert.Equal(308_000m, entry.AveragePrice);
    }

    [Fact]
    public async Task Leaves_price_per_square_metre_out_when_too_few_listings_state_an_area()
    {
        string database = Guid.NewGuid().ToString();
        await using (PlatformDbContext context = Create(database))
        {
            Add(context, SyrianGovernorate.Aleppo, "الجميلية", TransactionIntent.Rent, 300m, 100m, AreaUnit.SquareMeter);
            Add(context, SyrianGovernorate.Aleppo, "الجميلية", TransactionIntent.Rent, 400m, 120m, AreaUnit.SquareMeter);
            Add(context, SyrianGovernorate.Aleppo, "الجميلية", TransactionIntent.Rent, 500m, null, null);
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        var query = new PostgreSqlAreaPriceReportQuery(reader);
        AreaPriceReportEntry governorate = Assert.Single(await query.GetGovernorateReportAsync());
        AreaPriceReportEntry district = Assert.Single(await query.GetDistrictReportAsync(SyrianGovernorate.Aleppo));

        Assert.Equal(3, governorate.ListingCount);
        Assert.Equal(2, governorate.AreaListingCount);
        Assert.Null(governorate.AveragePricePerSquareMeter);
        Assert.Equal(("الجميلية", "Rent"), (district.Area, district.TransactionIntent));
        Assert.Null(district.AveragePricePerSquareMeter);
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
            [("الإنشاءات", (decimal?)800m), ("الوعر", 500m)],
            entries.Select(entry => (entry.Area, entry.AveragePricePerSquareMeter)));
    }

    [Fact]
    public void Price_per_square_metre_is_computed_in_one_filtered_average_in_the_database()
    {
        using var context = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql("Host=localhost;Database=diyarak_price_report_query_test").Options);
        var query = new PostgreSqlAreaPriceReportQuery(context);

        string governorateSql = query.GovernorateGroups().ToQueryString();
        string districtSql = query.DistrictGroups(SyrianGovernorate.Damascus).ToQueryString();

        foreach (string sql in new[] { governorateSql, districtSql })
        {
            // One grouped query: the average divides by the area only for rows the filter keeps.
            Assert.Contains("avg(l.price_amount / CASE", sql, StringComparison.Ordinal);
            Assert.Contains(") FILTER (WHERE CASE", sql, StringComparison.Ordinal);
            Assert.Contains(">= 10.0", sql, StringComparison.Ordinal);
            Assert.Contains("p0.living_area_value * 1000.0", sql, StringComparison.Ordinal);
            Assert.Contains("HAVING count(*)::int >= 3", sql, StringComparison.Ordinal);
            Assert.DoesNotContain("LATERAL", sql, StringComparison.Ordinal);
        }
    }

    private static void Add(
        PlatformDbContext context,
        SyrianGovernorate governorate,
        string district,
        TransactionIntent intent,
        decimal price,
        decimal? area,
        AreaUnit? unit)
    {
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
            Id = Guid.NewGuid(),
            PublisherUserId = Guid.NewGuid(),
            SubjectId = propertyId,
            SubjectType = MarketListingSubjectTypes.Property,
            Status = (int)ListingStatus.Published,
            Version = 1,
            TransactionIntent = (int)intent,
            PriceIsOnRequest = false,
            PriceAmount = price,
            PriceCurrency = "USD",
        });
    }

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
