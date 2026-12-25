using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlStaleListingQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 3, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Since = Now.AddDays(-60);
    private static readonly DateTimeOffset AskedBefore = Now.AddDays(-7);

    [Fact]
    public async Task Listings_due_for_a_request_are_unconfirmed_since_the_cutoff_and_not_asked_since_their_last_featuring()
    {
        await using PlatformDbContext context = Create();
        MarketListingRecord oldest = Add(context, confirmedDaysAgo: 200);
        MarketListingRecord old = Add(context, confirmedDaysAgo: 61);
        MarketListingRecord askedBeforeFeaturing = Add(context, confirmedDaysAgo: 100, askedDaysAgo: 80);
        MarketListingRecord askedAfterFeaturing = Add(context, confirmedDaysAgo: 120, askedDaysAgo: 65);
        Add(context, confirmedDaysAgo: 150, askedDaysAgo: 3);
        Add(context, confirmedDaysAgo: 59);
        Add(context, confirmedDaysAgo: 300, status: ListingStatus.Paused);
        Add(context, confirmedDaysAgo: 300, status: ListingStatus.Suspended);
        Add(context, confirmedDaysAgo: null, status: ListingStatus.Draft);
        context.MarketListingPromotions.AddRange(
            Promotion(askedBeforeFeaturing.Id, Now.AddDays(-79), Now.AddDays(-70)),
            Promotion(askedAfterFeaturing.Id, Now.AddDays(-100), Now.AddDays(-90)));
        await context.SaveChangesAsync();

        var query = new PostgreSqlStaleListingQuery(context);

        Assert.Equal([oldest.Id, askedBeforeFeaturing.Id, old.Id], await query.ListDueForConfirmationRequestAsync(Since, 10));
        Assert.Equal([oldest.Id, askedBeforeFeaturing.Id], await query.ListDueForConfirmationRequestAsync(Since, 2));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => query.ListDueForConfirmationRequestAsync(Since, 0));
    }

    [Fact]
    public async Task Listings_due_for_expiry_were_asked_before_the_cutoff_and_not_featured_since()
    {
        await using PlatformDbContext context = Create();
        MarketListingRecord oldest = Add(context, confirmedDaysAgo: 200, askedDaysAgo: 8);
        MarketListingRecord old = Add(context, confirmedDaysAgo: 61, askedDaysAgo: 30);
        MarketListingRecord featuredBeforeAsking = Add(context, confirmedDaysAgo: 100, askedDaysAgo: 20);
        MarketListingRecord featuredAfterAsking = Add(context, confirmedDaysAgo: 100, askedDaysAgo: 80);
        Add(context, confirmedDaysAgo: 150, askedDaysAgo: 6);
        Add(context, confirmedDaysAgo: 150);
        Add(context, confirmedDaysAgo: 59, askedDaysAgo: 8);
        context.MarketListingPromotions.AddRange(
            Promotion(featuredBeforeAsking.Id, Now.AddDays(-90), Now.AddDays(-61)),
            Promotion(featuredAfterAsking.Id, Now.AddDays(-79), Now.AddDays(-70)));
        await context.SaveChangesAsync();

        var query = new PostgreSqlStaleListingQuery(context);

        Assert.Equal([oldest.Id, featuredBeforeAsking.Id, old.Id], await query.ListDueForExpiryAsync(Since, AskedBefore, 10));
        Assert.Equal([oldest.Id], await query.ListDueForExpiryAsync(Since, AskedBefore, 1));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => query.ListDueForExpiryAsync(Since, AskedBefore, 0));
    }

    [Fact]
    public async Task A_listing_featured_after_the_cutoff_is_not_due_until_the_period_after_its_featuring()
    {
        await using PlatformDbContext context = Create();
        MarketListingRecord featuredNow = Add(context, confirmedDaysAgo: 90, askedDaysAgo: 8);
        MarketListingRecord featuredRecently = Add(context, confirmedDaysAgo: 90);
        MarketListingRecord featuredLater = Add(context, confirmedDaysAgo: 90);
        MarketListingRecord featuredLongAgo = Add(context, confirmedDaysAgo: 90);
        context.MarketListingPromotions.AddRange(
            Promotion(featuredNow.Id, Now.AddDays(-3), Now.AddDays(4)),
            Promotion(featuredRecently.Id, Now.AddDays(-40), Now.AddDays(-10)),
            Promotion(featuredLater.Id, Now.AddDays(5), Now.AddDays(12)),
            Promotion(featuredLongAgo.Id, Now.AddDays(-90), Now.AddDays(-61)));
        await context.SaveChangesAsync();

        var query = new PostgreSqlStaleListingQuery(context);

        Assert.Equal([featuredLongAgo.Id], await query.ListDueForConfirmationRequestAsync(Since, 10));
        Assert.Empty(await query.ListDueForExpiryAsync(Since, AskedBefore, 10));
        Assert.True(await query.WasFeaturedSinceAsync(featuredRecently.Id, Since));
        Assert.True(await query.WasFeaturedSinceAsync(featuredLater.Id, Since));
        Assert.False(await query.WasFeaturedSinceAsync(featuredLongAgo.Id, Since));
    }

    [Fact]
    public async Task The_latest_featuring_end_of_each_listing_is_found()
    {
        await using PlatformDbContext context = Create();
        Guid stacked = Guid.NewGuid();
        Guid once = Guid.NewGuid();
        context.MarketListingPromotions.AddRange(
            Promotion(stacked, Now.AddDays(-3), Now.AddDays(4)),
            Promotion(stacked, Now.AddDays(4), Now.AddDays(11)),
            Promotion(once, Now.AddDays(-90), Now.AddDays(-61)),
            Promotion(Guid.NewGuid(), Now, Now.AddDays(7)));
        await context.SaveChangesAsync();

        var query = new PostgreSqlStaleListingQuery(context);
        IReadOnlyDictionary<Guid, DateTimeOffset> until = await query.FindFeaturedUntilAsync([stacked, once, Guid.NewGuid()]);

        Assert.Equal(
            [(stacked, Now.AddDays(11)), (once, Now.AddDays(-61))],
            until.Select(item => (item.Key, item.Value)).OrderByDescending(item => item.Value));
        Assert.Empty(await query.FindFeaturedUntilAsync([]));
    }

    private static MarketListingRecord Add(
        PlatformDbContext context,
        int? confirmedDaysAgo,
        ListingStatus status = ListingStatus.Published,
        int? askedDaysAgo = null)
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());

        if (confirmedDaysAgo is { } days)
            listing.Publish(Now.AddDays(-days));

        if (askedDaysAgo is { } asked)
            listing.RequestConfirmation(Now.AddDays(-asked));

        if (status == ListingStatus.Paused)
            listing.Pause();
        else if (status == ListingStatus.Suspended)
            listing.Suspend("صور مضللة");

        MarketListingRecord record = MarketListingRecordMapper.FromDomain(listing);
        context.MarketListings.Add(record);
        return record;
    }

    private static MarketListingPromotionRecord Promotion(Guid listingId, DateTimeOffset startsAt, DateTimeOffset endsAt) =>
        new() { Id = Guid.NewGuid(), ListingId = listingId, OrderId = Guid.NewGuid(), StartsAt = startsAt, EndsAt = endsAt };

    private static PlatformDbContext Create() =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
}
