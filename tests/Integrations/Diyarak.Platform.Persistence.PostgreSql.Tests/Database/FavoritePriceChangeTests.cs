using Diyarak.Market.Application;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Which saved listings ask another price than when they were saved (ADR-0258).</summary>
[Collection(DatabaseTests.Name)]
public sealed class FavoritePriceChangeTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task Another_amount_currency_or_period_is_a_change_and_being_negotiable_is_not()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IListingFavoriteStore store = scope.ServiceProvider.GetRequiredService<IListingFavoriteStore>();
        IMarketListingRepository listings = scope.ServiceProvider.GetRequiredService<IMarketListingRepository>();
        Guid user = Guid.NewGuid();
        DateTimeOffset now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
        int saved = 0;

        Guid lower = await SaveAsync(Price(50_000), Price(45_000, negotiable: true));
        Guid onRequest = await SaveAsync(Price(50_000), ListingPrice.OnRequest());
        Guid currency = await SaveAsync(Price(500), Price(500, "EUR"));
        Guid period = await SaveAsync(Price(500), Price(500, period: RentPeriod.Month));
        await SaveAsync(Price(500), Price(500));
        await SaveAsync(Price(500), Price(500, negotiable: true));
        await SaveAsync(Price(500, period: RentPeriod.Month), Price(500, period: RentPeriod.Month, negotiable: true));
        await SaveAsync(ListingPrice.OnRequest(), Price(500));
        await SaveAsync(Price(500), Price(400), paused: true);
        await SaveAsync(Price(500), Price(400), by: Guid.NewGuid());

        IReadOnlyList<FavoritePriceChange> changes = await store.ListPriceChangesAsync(user, 10);

        Assert.Equal([lower, onRequest, currency, period], changes.Select(change => change.ListingId));
        Assert.Equal(new FavoritePriceChange(lower, "شقة", Price(50_000), Price(45_000, negotiable: true)), changes[0]);
        Assert.True(changes[1].Price.IsOnRequest);
        Assert.Equal(RentPeriod.Month, changes[3].Price.RentPeriod);
        Assert.Single(await store.ListPriceChangesAsync(user, 1));

        async Task<Guid> SaveAsync(ListingPrice before, ListingPrice after, bool paused = false, Guid? by = null)
        {
            var listing = new MarketListing(Guid.NewGuid(), Guid.NewGuid(), new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, after.RentPeriod is null ? TransactionIntent.Sell : TransactionIntent.Rent));
            listing.SetHeadline(new ListingHeadline("شقة"));
            listing.SetPrice(after);
            listing.Publish(now);
            if (paused)
                listing.Pause();
            await listings.AddAsync(listing);
            Assert.True(await store.AddAsync(by ?? user, listing.Id, before, now.AddMinutes(-saved++)));
            return listing.Id;
        }
    }

    private static ListingPrice Price(decimal amount, string currency = "USD", RentPeriod? period = null, bool negotiable = false) =>
        ListingPrice.Known(new Money(amount, Currency.Create(currency)), period, negotiable);
}
