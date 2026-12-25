using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Tests;

public sealed class ChangeListingStatusUseCaseTests
{
    [Fact]
    public async Task Owner_can_pause_resume_and_close_with_version_increments()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero));
        MarketListing listing = CreatePublished();
        var repository = new Repository(listing);
        var useCase = new ChangeListingStatusUseCase(repository, new StubMarketTransactionRunner(), clock);

        Result<long> paused = await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Pause);
        Assert.True(paused.IsSuccess);
        Assert.Equal(listing.Version + 1, paused.Value);
        Assert.Equal(ListingStatus.Paused, listing.Status);
        Assert.Equal(listing.Version, repository.LastExpectedVersion);

        Assert.True((await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Resume)).IsSuccess);
        Assert.Equal(ListingStatus.Published, listing.Status);

        Assert.True((await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Close, ListingClosureReason.Rented)).IsSuccess);
        Assert.Equal(ListingStatus.Closed, listing.Status);
        Assert.Equal(ListingClosureReason.Rented, listing.ClosureReason);
        Assert.Equal(clock.GetUtcNow(), listing.ClosedAt);
    }

    [Fact]
    public async Task A_suspended_listing_can_be_withdrawn_but_not_closed_as_sold()
    {
        MarketListing listing = CreatePublished();
        listing.Suspend("صور مضللة");
        var useCase = new ChangeListingStatusUseCase(new Repository(listing), new StubMarketTransactionRunner(), TimeProvider.System);

        Assert.Equal(
            ChangeListingStatusErrors.InvalidTransition,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Close, ListingClosureReason.Sold)).Error);
        Assert.Equal(ListingStatus.Suspended, listing.Status);
        Assert.True((await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Close, ListingClosureReason.Withdrawn)).IsSuccess);
        Assert.Equal(ListingStatus.Closed, listing.Status);
    }

    [Fact]
    public async Task Owner_can_withdraw_a_listing_from_review_only_while_it_waits()
    {
        MarketListing listing = CreateReadyDraft();
        listing.SubmitForReview(DateTimeOffset.UnixEpoch);
        var repository = new Repository(listing);
        var useCase = new ChangeListingStatusUseCase(repository, new StubMarketTransactionRunner(), TimeProvider.System);

        Result<long> withdrawn = await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Withdraw);

        Assert.True(withdrawn.IsSuccess);
        Assert.Equal(listing.Version + 1, withdrawn.Value);
        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Null(listing.ReviewRequestedAt);

        Assert.Equal(
            ChangeListingStatusErrors.InvalidTransition,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Withdraw)).Error);
        Assert.Equal(
            ChangeListingStatusErrors.InvalidRequest,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Withdraw, ListingClosureReason.Withdrawn)).Error);
    }

    [Fact]
    public async Task Owner_can_confirm_a_published_listing_and_resuming_an_expired_one_confirms_it()
    {
        var clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 25, 9, 0, 0, TimeSpan.Zero));
        MarketListing listing = CreatePublished();
        var useCase = new ChangeListingStatusUseCase(new Repository(listing), new StubMarketTransactionRunner(), clock);

        Result<long> confirmed = await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Confirm);

        Assert.True(confirmed.IsSuccess);
        Assert.Equal(listing.Version + 1, confirmed.Value);
        Assert.Equal(clock.GetUtcNow(), listing.ConfirmedAt);
        Assert.Equal(
            ChangeListingStatusErrors.InvalidRequest,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Confirm, ListingClosureReason.Sold)).Error);

        listing.Expire(clock.GetUtcNow());
        clock.Advance(TimeSpan.FromDays(1));

        Assert.Equal(
            ChangeListingStatusErrors.InvalidTransition,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Confirm)).Error);
        Assert.True((await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Resume)).IsSuccess);
        Assert.Equal((ListingStatus.Published, (DateTimeOffset?)null, (DateTimeOffset?)clock.GetUtcNow()), (listing.Status, listing.ExpiredAt, listing.ConfirmedAt));
    }

    [Fact]
    public async Task Non_owner_gets_concealed_not_found()
    {
        MarketListing listing = CreatePublished();
        var useCase = new ChangeListingStatusUseCase(new Repository(listing), new StubMarketTransactionRunner(), TimeProvider.System);

        Result<long> result = await useCase.ExecuteAsync(listing.Id, Guid.NewGuid(), ListingStatusChange.Pause);

        Assert.Equal(ChangeListingStatusErrors.NotFound, result.Error);
        Assert.Equal(ListingStatus.Published, listing.Status);
    }

    [Fact]
    public async Task Invalid_transition_and_invalid_requests_are_rejected()
    {
        MarketListing listing = CreatePublished();
        var repository = new Repository(listing);
        var useCase = new ChangeListingStatusUseCase(repository, new StubMarketTransactionRunner(), TimeProvider.System);

        Assert.Equal(
            ChangeListingStatusErrors.InvalidTransition,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Resume)).Error);
        Assert.Equal(
            ChangeListingStatusErrors.InvalidRequest,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Close)).Error);
        Assert.Equal(
            ChangeListingStatusErrors.InvalidRequest,
            (await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Pause, ListingClosureReason.Sold)).Error);
        Assert.Equal(
            ChangeListingStatusErrors.InvalidRequest,
            (await useCase.ExecuteAsync(Guid.Empty, listing.PublisherUserId, ListingStatusChange.Pause)).Error);
        Assert.Null(repository.LastExpectedVersion);
    }

    [Fact]
    public async Task Concurrent_save_failure_is_reported()
    {
        MarketListing listing = CreatePublished();
        var useCase = new ChangeListingStatusUseCase(new Repository(listing, saveAccepted: false), new StubMarketTransactionRunner(), TimeProvider.System);

        Result<long> result = await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId, ListingStatusChange.Pause);

        Assert.Equal(ChangeListingStatusErrors.ConcurrentModification, result.Error);
    }

    private static MarketListing CreatePublished()
    {
        MarketListing listing = CreateReadyDraft();
        listing.Publish();
        return listing;
    }

    private static MarketListing CreateReadyDraft()
    {
        var listing = new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
        listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
        listing.SetHeadline(new ListingHeadline("Apartment"));
        listing.SetPrice(ListingPrice.OnRequest());
        return listing;
    }

    private sealed class Repository(MarketListing listing, bool saveAccepted = true) : IMarketListingRepository
    {
        public long? LastExpectedVersion { get; private set; }

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(listing.Id == listingId ? listing : null);

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([listing]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default)
        {
            LastExpectedVersion = expectedVersion;
            return Task.FromResult(saveAccepted);
        }
    }
}
