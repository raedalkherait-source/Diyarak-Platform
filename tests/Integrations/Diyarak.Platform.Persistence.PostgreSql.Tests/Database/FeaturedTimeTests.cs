using Diyarak.Market.Application;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Featured time that a suspension took, given back (ADR-0274).</summary>
[Collection(DatabaseTests.Name)]
public sealed class FeaturedTimeTests(PostgreSqlDatabase database)
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    [PostgreSqlFact]
    public async Task Periods_are_counted_where_they_overlap_and_the_latest_ends_later()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IListingPromotionStore promotions = scope.ServiceProvider.GetRequiredService<IListingPromotionStore>();
        Guid listing = Guid.NewGuid(), other = Guid.NewGuid();
        // Two periods, one after the other, and another listing's.
        await promotions.AddAsync(listing, Guid.NewGuid(), Start, Start.AddDays(7));
        await promotions.AddAsync(listing, Guid.NewGuid(), Start.AddDays(7), Start.AddDays(14));
        await promotions.AddAsync(other, Guid.NewGuid(), Start, Start.AddDays(7));

        Assert.Equal(TimeSpan.FromDays(4), await promotions.FindPassedAsync(listing, Start.AddDays(5), Start.AddDays(9)));
        Assert.Equal(TimeSpan.FromDays(1), await promotions.FindPassedAsync(listing, Start.AddDays(13), Start.AddDays(20)));
        Assert.Equal(TimeSpan.Zero, await promotions.FindPassedAsync(listing, Start.AddDays(14), Start.AddDays(20)));

        // Still running: the end moves.
        await promotions.GiveBackAsync(listing, TimeSpan.FromDays(4), Start.AddDays(9));
        Assert.Equal(Start.AddDays(18), await promotions.FindActiveUntilAsync(listing, Start.AddDays(9)));
        // Ended meanwhile: it runs again from now.
        await promotions.GiveBackAsync(listing, TimeSpan.FromDays(1), Start.AddDays(30));
        Assert.Equal(Start.AddDays(31), await promotions.FindActiveUntilAsync(listing, Start.AddDays(30)));
        Assert.Equal(Start.AddDays(7), await promotions.FindActiveUntilAsync(other, Start));
        await promotions.GiveBackAsync(Guid.NewGuid(), TimeSpan.FromDays(1), Start);
    }

    [PostgreSqlFact]
    public async Task Ends_are_listed_for_published_listings_without_a_waiting_payment()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IListingPromotionStore promotions = scope.ServiceProvider.GetRequiredService<IListingPromotionStore>();
        Guid owner = Guid.NewGuid();
        MarketListing ending = await AddAsync(owner), extended = await AddAsync(owner), paused = await AddAsync(owner, listing => listing.Pause()),
            paid = await AddAsync(owner), another = await AddAsync(Guid.NewGuid());
        await AddAsync(owner); // Never featured.
        foreach (MarketListing listing in new[] { ending, extended, paused, paid, another })
            await promotions.AddAsync(listing.Id, Guid.NewGuid(), Start, Start.AddDays(7));
        await promotions.AddAsync(extended.Id, Guid.NewGuid(), Start.AddDays(7), Start.AddDays(37));
        Assert.True(await scope.ServiceProvider.GetRequiredService<IPaymentOrderStore>().TryAddAsync(PaymentOrder.Create(
            Guid.NewGuid(), owner, PaymentProduct.FeaturedListing7Days, paid.Id, new PaymentPrice(500m, "SYP"), PaymentMethod.BankTransfer, "REF1", Start)));

        FeaturedPeriodEnd found = Assert.Single(await promotions.ListEndsAsync(owner, Start.AddDays(6), Start.AddDays(8), 10));
        Assert.Equal((ending.Id, "شقة", Start.AddDays(7)), (found.ListingId, found.Headline, found.EndsAt));
        Assert.Empty(await promotions.ListEndsAsync(owner, Start.AddDays(7), Start.AddDays(8), 10));

        async Task<MarketListing> AddAsync(Guid publisher, Action<MarketListing>? change = null)
        {
            var listing = new MarketListing(Guid.NewGuid(), publisher, new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            listing.SetHeadline(new ListingHeadline("شقة"));
            listing.SetPrice(ListingPrice.OnRequest());
            listing.Publish(Start);
            change?.Invoke(listing);
            await scope.ServiceProvider.GetRequiredService<IMarketListingRepository>().AddAsync(listing);
            return listing;
        }
    }
}
