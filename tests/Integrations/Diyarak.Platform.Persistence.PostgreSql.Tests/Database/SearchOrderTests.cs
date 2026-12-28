using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>The order chosen on the search page (ADR-0211).</summary>
[Collection(DatabaseTests.Name)]
public sealed class SearchOrderTests(PostgreSqlDatabase database)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [PostgreSqlFact]
    public async Task Results_follow_the_chosen_order_after_the_featured_ones_on_every_page()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        PlatformDbContext context = scope.ServiceProvider.GetRequiredService<PlatformDbContext>();
        var first = Guid.NewGuid();
        Guid publisher = first;
        var names = new Dictionary<Guid, string>();

        // From the oldest to the newest.
        Add("unpriced", null, null, 90, AreaUnit.SquareMeter);
        Add("cheap", 20_000, "USD", 60, AreaUnit.SquareMeter);
        Add("dear", 90_000, "USD", 2, AreaUnit.Dunum);
        Add("lira", 500_000, "SYP", 1, AreaUnit.Hectare);
        Add("lira-dear", 900_000, "SYP", null, null);
        Add("cheap-newer", 20_000, "USD", 1_000, AreaUnit.SquareFoot);
        Guid featured = Add("featured", 50_000, "USD", 10, AreaUnit.SquareMeter);
        Promote(featured);
        await context.SaveChangesAsync();
        IPublishedListingQuery query = scope.ServiceProvider.GetRequiredService<IPublishedListingQuery>();

        await AssertOrderAsync(PublishedListingOrder.Newest, "featured cheap-newer lira-dear lira dear cheap unpriced");
        await AssertOrderAsync(PublishedListingOrder.PriceAscending, "featured cheap-newer cheap dear lira lira-dear unpriced");
        await AssertOrderAsync(PublishedListingOrder.PriceDescending, "featured dear cheap-newer cheap lira-dear lira unpriced");

        // Rents are compared by the month (ADR-0224): 1,200 a year is less than 20 a day, and that less than 700 a month.
        publisher = Guid.NewGuid();
        Add("monthly", 700, "USD", null, null, RentPeriod.Month);
        Add("yearly", 1_200, "USD", null, null, RentPeriod.Year);
        Add("daily", 20, "USD", null, null, RentPeriod.Day);
        await context.SaveChangesAsync();
        await AssertOrderAsync(PublishedListingOrder.PriceAscending, "yearly daily monthly");
        IReadOnlyList<PublishedListingProjection> affordable = await query.ListPageAsync(0, 20, new PublishedListingSearchCriteria
        {
            PublisherUserId = publisher,
            Price = new PublishedListingPriceSearchCriteria(100, 600, Currency.Create("USD")),
        });
        Assert.Equal("daily yearly", Names(affordable));
        Assert.Equal(1_200, affordable[^1].Listing.Price!.Amount?.Amount);
        publisher = first;
        await AssertOrderAsync(PublishedListingOrder.LargestArea, "featured lira dear cheap-newer unpriced cheap lira-dear");
        // 45, 215 and 333 dollars, then pounds, then without a price or an area.
        await AssertOrderAsync(PublishedListingOrder.SquareMeterPriceAscending, "featured dear cheap-newer cheap lira lira-dear unpriced");

        publisher = Guid.NewGuid();
        Add("mistyped", 100, "USD", 0, AreaUnit.SquareMeter);
        Add("yearly", 1_200, "USD", 100, AreaUnit.SquareMeter, RentPeriod.Year);
        Add("monthly", 200, "USD", 100, AreaUnit.SquareMeter, RentPeriod.Month);
        await context.SaveChangesAsync();
        await AssertOrderAsync(PublishedListingOrder.SquareMeterPriceAscending, "yearly monthly mistyped");
        publisher = first;

        // An older one is featured too: the list of what is new keeps it in its place (ADR-0213).
        Promote(names.Single(item => item.Value == "cheap").Key);
        await context.SaveChangesAsync();
        await AssertOrderAsync(PublishedListingOrder.Newest, "featured cheap", PublishedFeaturedListings.Only);
        await AssertOrderAsync(PublishedListingOrder.PriceAscending, "cheap featured", PublishedFeaturedListings.Only);
        await AssertOrderAsync(PublishedListingOrder.Newest, "featured cheap-newer lira-dear lira dear cheap unpriced", PublishedFeaturedListings.Mixed);
        IReadOnlyList<PublishedListingProjection> newest = await query.ListPageAsync(
            0, 20, new PublishedListingSearchCriteria { PublisherUserId = publisher, Featured = PublishedFeaturedListings.Mixed });
        Assert.Equal("featured cheap", Names(newest.Where(item => item.IsFeatured)));

        async Task AssertOrderAsync(PublishedListingOrder order, string expected, PublishedFeaturedListings place = PublishedFeaturedListings.First)
        {
            var criteria = new PublishedListingSearchCriteria { PublisherUserId = publisher, Order = order, Featured = place };
            Assert.Equal(expected, Names(await query.ListPageAsync(0, 20, criteria)));

            List<PublishedListingProjection> paged = [];
            for (int skip = 0; skip < 8; skip += 2)
                paged.AddRange(await query.ListPageAsync(skip, 2, criteria));
            Assert.Equal(expected, Names(paged));
        }

        void Promote(Guid listing) =>
            context.MarketListingPromotions.Add(new MarketListingPromotionRecord { Id = Guid.NewGuid(), ListingId = listing, OrderId = Guid.NewGuid(), StartsAt = Now.AddDays(-1), EndsAt = Now.AddDays(1) });

        string Names(IEnumerable<PublishedListingProjection> found) => string.Join(' ', found.Select(item => names[item.Listing.Id]));

        Guid Add(string name, decimal? price, string? currency, decimal? area, AreaUnit? unit, RentPeriod? period = null)
        {
            var id = Guid.NewGuid();
            var propertyId = Guid.NewGuid();
            context.MarketProperties.Add(new MarketPropertyRecord
            {
                Id = propertyId,
                OwnerUserId = publisher,
                Version = 1,
                Category = 1,
                City = "حلب",
                LivingAreaValue = area,
                LivingAreaUnit = (int?)unit,
            });
            context.MarketListings.Add(new MarketListingRecord
            {
                Id = id,
                PublisherUserId = publisher,
                SubjectId = propertyId,
                SubjectType = MarketListingSubjectTypes.Property,
                Status = (int)ListingStatus.Published,
                Version = 1,
                PublishingRole = (int)PublishingRole.Owner,
                TransactionIntent = (int)(period is null ? TransactionIntent.Sell : TransactionIntent.Rent),
                Headline = name,
                PriceIsOnRequest = price is null,
                PriceAmount = price,
                PriceCurrency = currency,
                PricePeriod = (int?)period,
                FirstPublishedAt = Now.AddMinutes(names.Count - 100),
                ConfirmedAt = Now,
            });
            names[id] = name;
            return id;
        }
    }
}
