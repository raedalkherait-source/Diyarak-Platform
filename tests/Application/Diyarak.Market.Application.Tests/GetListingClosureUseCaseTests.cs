using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application.Tests;

public sealed class GetListingClosureUseCaseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(ListingClosureReason.Sold)]
    [InlineData(ListingClosureReason.Rented)]
    public async Task A_sold_or_rented_listing_says_so_for_90_days(ListingClosureReason reason)
    {
        MarketListing listing = CreatePublished();
        listing.Close(reason, Now);
        MarketProperty property = CreateProperty(listing);
        var clock = new FakeTimeProvider(Now);
        var useCase = new GetListingClosureUseCase(new Listings(listing), new Properties(property), clock);

        Result<ListingClosureProjection> closure = await useCase.ExecuteAsync(listing.Id);

        Assert.True(closure.IsSuccess);
        Assert.Equal(
            new ListingClosureProjection(listing.Id, reason, TransactionIntent.Sell, PropertyCategory.Apartment, null, SyrianGovernorate.Damascus),
            closure.Value);

        clock.Advance(TimeSpan.FromDays(90) - TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync(listing.Id)).IsSuccess);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(GetListingErrors.NotFound, (await useCase.ExecuteAsync(listing.Id)).Error);
    }

    [Fact]
    public async Task Every_other_listing_is_simply_not_found()
    {
        MarketListing published = CreatePublished();
        MarketListing paused = CreatePublished();
        paused.Pause();
        MarketListing suspended = CreatePublished();
        suspended.Suspend("صور مضللة");
        MarketListing withdrawn = CreatePublished();
        withdrawn.Close(ListingClosureReason.Withdrawn, Now);
        MarketListing closedBeforeTheTimeWasRecorded = CreatePublished();
        closedBeforeTheTimeWasRecorded.Close(ListingClosureReason.Sold);

        foreach (MarketListing listing in new[] { published, paused, suspended, withdrawn, closedBeforeTheTimeWasRecorded })
        {
            var useCase = new GetListingClosureUseCase(new Listings(listing), new Properties(CreateProperty(listing)), new FakeTimeProvider(Now));
            Assert.Equal(GetListingErrors.NotFound, (await useCase.ExecuteAsync(listing.Id)).Error);
        }

        var empty = new GetListingClosureUseCase(new Listings(null), new Properties(null), new FakeTimeProvider(Now));
        Assert.Equal(GetListingErrors.NotFound, (await empty.ExecuteAsync(Guid.NewGuid())).Error);
        Assert.Equal(GetListingErrors.InvalidIdentifier, (await empty.ExecuteAsync(Guid.Empty)).Error);
    }

    private static MarketListing CreatePublished()
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("شقة في المزة"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.Publish(Now.AddDays(-30));
        return listing;
    }

    private static MarketProperty CreateProperty(MarketListing listing) =>
        new(
            listing.SubjectReference.SubjectId,
            PropertyCategory.Apartment,
            new PropertyAddress("شارع الجلاء", "1", null, "دمشق", null, SyrianGovernorate.Damascus));

    private sealed class Listings(MarketListing? listing) : IMarketListingRepository
    {
        public Task<MarketListing?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(listing?.Id == id ? listing : null);

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task AddAsync(MarketListing added, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrySaveAsync(MarketListing saved, long expectedVersion, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class Properties(MarketProperty? property) : IMarketPropertyRepository
    {
        public Task<MarketProperty?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(property?.Id == id ? property : null);

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task AddAsync(MarketProperty added, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrySaveAsync(MarketProperty saved, long expectedVersion, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
