using Diyarak.Market.Application;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlListingFavoriteStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ClosedAfter = Now - MarketListing.PublicClosurePeriod;
    private static readonly Guid User = Guid.NewGuid();

    [Fact]
    public async Task Only_published_listings_are_listed_and_counted()
    {
        await using PlatformDbContext context = Create();
        Guid earlier = Save(context, savedDaysAgo: 5);
        Guid later = Save(context, savedDaysAgo: 1);
        Save(context, savedDaysAgo: 2, change: listing => listing.Pause());
        Save(context, savedDaysAgo: 3, change: listing => listing.Suspend("صور مضللة"));
        Save(context, savedDaysAgo: 4, change: listing => listing.Close(ListingClosureReason.Sold, Now));
        Save(context, savedDaysAgo: 1, user: Guid.NewGuid());
        await context.SaveChangesAsync();
        var store = new PostgreSqlListingFavoriteStore(context);

        IReadOnlyList<PublishedListingProjection> published = await store.ListPublishedAsync(User, 0, 10);

        Assert.Equal([later, earlier], published.Select(item => item.Listing.Id));
        Assert.Equal(2, await store.CountPublishedAsync(User));
    }

    [Fact]
    public async Task The_price_is_kept_as_it_was_when_the_listing_was_saved()
    {
        await using PlatformDbContext context = Create();
        Guid rent = Save(context, savedDaysAgo: 1, user: Guid.NewGuid());
        Guid onRequest = Save(context, savedDaysAgo: 1, user: Guid.NewGuid());
        await context.SaveChangesAsync();
        var store = new PostgreSqlListingFavoriteStore(context);
        var price = ListingPrice.Known(new Money(2_400, Currency.Create("USD")), RentPeriod.Year);

        await store.AddAsync(User, rent, price, Now);
        await store.AddAsync(User, onRequest, ListingPrice.OnRequest(), Now.AddMinutes(-1));

        Assert.Equal([price, null], (await store.ListPublishedAsync(User, 0, 10)).Select(item => item.SavedPrice));
    }

    [Fact]
    public async Task Ended_ones_are_those_sold_or_rented_within_the_period_most_recently_saved_first()
    {
        await using PlatformDbContext context = Create();
        Guid sold = Save(context, savedDaysAgo: 30, headline: "شقة في المزة", change: listing => listing.Close(ListingClosureReason.Sold, Now.AddDays(-1)));
        Guid rented = Save(context, savedDaysAgo: 10, headline: "محل في الحمرا", change: listing => listing.Close(ListingClosureReason.Rented, ClosedAfter.AddTicks(10)));
        Save(context, savedDaysAgo: 9, change: listing => listing.Close(ListingClosureReason.Sold, ClosedAfter));
        Save(context, savedDaysAgo: 8, change: listing => listing.Close(ListingClosureReason.Withdrawn, Now.AddDays(-1)));
        Save(context, savedDaysAgo: 7, change: listing => listing.Close(ListingClosureReason.Sold));
        Save(context, savedDaysAgo: 6);
        Save(context, savedDaysAgo: 5, change: listing => listing.Pause());
        Save(context, savedDaysAgo: 4, user: Guid.NewGuid(), change: listing => listing.Close(ListingClosureReason.Sold, Now.AddDays(-1)));
        await context.SaveChangesAsync();
        var store = new PostgreSqlListingFavoriteStore(context);

        IReadOnlyList<EndedFavorite> ended = await store.ListEndedAsync(User, ClosedAfter, 10);

        Assert.Equal(
            [
                new EndedFavorite(rented, "محل في الحمرا", ListingClosureReason.Rented, Now.AddDays(-10)),
                new EndedFavorite(sold, "شقة في المزة", ListingClosureReason.Sold, Now.AddDays(-30)),
            ],
            ended);
        Assert.Equal([rented], (await store.ListEndedAsync(User, ClosedAfter, 1)).Select(item => item.ListingId));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => store.ListEndedAsync(User, ClosedAfter, 0));
    }

    private static Guid Save(
        PlatformDbContext context,
        int savedDaysAgo,
        string headline = "Apartment",
        Guid? user = null,
        Action<MarketListing>? change = null)
    {
        Guid propertyId = Guid.NewGuid();
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(propertyId, MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline(headline));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish(Now.AddDays(-100));
        change?.Invoke(listing);

        context.MarketListings.Add(MarketListingRecordMapper.FromDomain(listing));
        context.MarketProperties.Add(new MarketPropertyRecord { Id = propertyId, OwnerUserId = listing.PublisherUserId, Version = 1, Category = 1, City = "دمشق" });
        context.MarketListingFavorites.Add(new MarketListingFavoriteRecord { UserId = user ?? User, ListingId = listing.Id, CreatedAt = Now.AddDays(-savedDaysAgo) });
        return listing.Id;
    }

    private static PlatformDbContext Create() =>
        new(new DbContextOptionsBuilder<PlatformDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
}
