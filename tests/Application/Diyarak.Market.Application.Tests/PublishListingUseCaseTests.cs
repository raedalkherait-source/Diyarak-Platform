using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Tests;

public sealed class PublishListingUseCaseTests
{
    [Fact]
    public async Task ExecuteAsync_returns_validation_failure_for_empty_listing_identifier()
    {
        var repository =
            new StubMarketListingRepository(storedListing: null);

        var checker =
            new StubPropertyExistenceChecker(exists: true);

        var transactionRunner =
            new StubMarketTransactionRunner();

        var useCase =
            new PublishListingUseCase(
                repository,
                checker,
                transactionRunner,
                new PermissiveCounter(),
                new EmptyAgencyRepository(),
                new EmptyPackageRepository());

        Result result =
            await useCase.ExecuteAsync(Guid.Empty, Guid.NewGuid());

        Assert.True(result.IsFailure);
        Assert.Equal(
            PublishListingErrors.InvalidIdentifier,
            result.Error);
        Assert.Null(repository.LastRequestedId);
        Assert.Null(repository.SavedListing);
        Assert.Equal(0, checker.CallCount);
        Assert.Equal(0, transactionRunner.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_returns_validation_failure_for_empty_actor_identifier()
    {
        var repository =
            new StubMarketListingRepository(storedListing: null);

        var checker =
            new StubPropertyExistenceChecker(exists: true);

        var transactionRunner =
            new StubMarketTransactionRunner();

        var useCase =
            new PublishListingUseCase(
                repository,
                checker,
                transactionRunner,
                new PermissiveCounter(),
                new EmptyAgencyRepository(),
                new EmptyPackageRepository());

        Result result =
            await useCase.ExecuteAsync(
                Guid.NewGuid(),
                Guid.Empty);

        Assert.True(result.IsFailure);
        Assert.Equal(
            PublishListingErrors.InvalidActorIdentifier,
            result.Error);
        Assert.Null(repository.LastRequestedId);
        Assert.Null(repository.SavedListing);
        Assert.Equal(0, checker.CallCount);
        Assert.Equal(0, transactionRunner.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_returns_not_found_when_listing_does_not_exist()
    {
        var repository =
            new StubMarketListingRepository(storedListing: null);

        var checker =
            new StubPropertyExistenceChecker(exists: true);

        var useCase =
            new PublishListingUseCase(repository, checker, new StubMarketTransactionRunner(), new PermissiveCounter(), new EmptyAgencyRepository(), new EmptyPackageRepository());

        Guid listingId = Guid.NewGuid();
        Guid actorUserId = Guid.NewGuid();

        Result result =
            await useCase.ExecuteAsync(listingId, actorUserId);

        Assert.True(result.IsFailure);
        Assert.Equal(PublishListingErrors.NotFound, result.Error);
        Assert.Equal(listingId, repository.LastRequestedId);
        Assert.Null(repository.SavedListing);
        Assert.Equal(0, checker.CallCount);
    }

    [Fact]
    public async Task ExecuteAsync_returns_not_found_when_actor_does_not_own_listing()
    {
        MarketListing listing = CreateReadyListing();
        Guid actorUserId = Guid.NewGuid();

        Assert.NotEqual(
            listing.PublisherUserId,
            actorUserId);

        var repository =
            new StubMarketListingRepository(listing);

        var checker =
            new StubPropertyExistenceChecker(exists: true);

        var useCase =
            new PublishListingUseCase(repository, checker, new StubMarketTransactionRunner(), new PermissiveCounter(), new EmptyAgencyRepository(), new EmptyPackageRepository());

        Result result =
            await useCase.ExecuteAsync(
                listing.Id,
                actorUserId);

        Assert.True(result.IsFailure);
        Assert.Equal(
            PublishListingErrors.NotFound,
            result.Error);
        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Equal(listing.Id, repository.LastRequestedId);
        Assert.Null(repository.SavedListing);
        Assert.Equal(0, checker.CallCount);
    }
    [Fact]
    public async Task ExecuteAsync_returns_conflict_when_property_does_not_exist()
    {
        MarketListing listing = CreateReadyListing();

        var repository =
            new StubMarketListingRepository(listing);

        var checker =
            new StubPropertyExistenceChecker(exists: false);

        var useCase =
            new PublishListingUseCase(repository, checker, new StubMarketTransactionRunner(), new PermissiveCounter(), new EmptyAgencyRepository(), new EmptyPackageRepository());

        Result result =
            await useCase.ExecuteAsync(
                listing.Id,
                listing.PublisherUserId);

        Assert.True(result.IsFailure);
        Assert.Equal(
            PublishListingErrors.PropertyNotFound,
            result.Error);
        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Equal(
            listing.SubjectReference.SubjectId,
            checker.LastPropertyId);
        Assert.Null(repository.SavedListing);
    }

    [Fact]
    public async Task ExecuteAsync_returns_conflict_when_listing_cannot_be_published()
    {
        MarketListing listing = CreateDraftListing();

        var repository =
            new StubMarketListingRepository(listing);

        var checker =
            new StubPropertyExistenceChecker(exists: true);

        var useCase =
            new PublishListingUseCase(repository, checker, new StubMarketTransactionRunner(), new PermissiveCounter(), new EmptyAgencyRepository(), new EmptyPackageRepository());

        Result result =
            await useCase.ExecuteAsync(
                listing.Id,
                listing.PublisherUserId);

        Assert.True(result.IsFailure);
        Assert.Equal(
            PublishListingErrors.CannotPublish,
            result.Error);
        Assert.Equal(ListingStatus.Draft, listing.Status);
        Assert.Equal(
            listing.SubjectReference.SubjectId,
            checker.LastPropertyId);
        Assert.Null(repository.SavedListing);
    }

    [Fact]
    public async Task ExecuteAsync_publishes_and_saves_when_property_exists()
    {
        MarketListing listing = CreateReadyListing();

        var repository =
            new StubMarketListingRepository(listing);

        var checker =
            new StubPropertyExistenceChecker(exists: true);

        var useCase =
            new PublishListingUseCase(repository, checker, new StubMarketTransactionRunner(), new PermissiveCounter(), new EmptyAgencyRepository(), new EmptyPackageRepository(), new FakeTimeProvider(PublishNow));

        Result result =
            await useCase.ExecuteAsync(
                listing.Id,
                listing.PublisherUserId);

        Assert.True(result.IsSuccess);
        Assert.Equal(ListingStatus.Published, listing.Status);
        Assert.Equal(PublishNow, listing.PublishedAt);
        Assert.Equal(
            listing.SubjectReference.SubjectId,
            checker.LastPropertyId);
        Assert.Same(listing, repository.SavedListing);
        Assert.Equal(
            listing.Version,
            repository.LastExpectedVersion);
    }

    [Theory]
    [InlineData(ReviewBeforePublicationMode.Off, false, ListingStatus.Published)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, true, ListingStatus.Published)]
    [InlineData(ReviewBeforePublicationMode.NewPublishers, false, ListingStatus.PendingReview)]
    [InlineData(ReviewBeforePublicationMode.All, true, ListingStatus.PendingReview)]
    public async Task ExecuteAsync_sends_drafts_for_review_as_the_policy_says(
        ReviewBeforePublicationMode mode,
        bool publishedBefore,
        ListingStatus expected)
    {
        MarketListing listing = CreateReadyListing();
        var repository = new StubMarketListingRepository(listing);
        var history = new StubPublicationHistory(publishedBefore);
        var useCase = new PublishListingUseCase(
            repository,
            new StubPropertyExistenceChecker(exists: true),
            new StubMarketTransactionRunner(),
            new PermissiveCounter(),
            new EmptyAgencyRepository(),
            new EmptyPackageRepository(),
            new FakeTimeProvider(PublishNow),
            new ReviewBeforePublicationPolicy(mode, history));

        Result<ListingStatus> result = await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId);

        Assert.True(result.IsSuccess);
        Assert.Equal(expected, result.Value);
        Assert.Equal(expected, listing.Status);
        Assert.Same(listing, repository.SavedListing);
        if (expected == ListingStatus.PendingReview)
        {
            Assert.Null(listing.PublishedAt);
            Assert.Equal(PublishNow, listing.ReviewRequestedAt);
        }
        else
        {
            Assert.Equal(PublishNow, listing.PublishedAt);
        }

        // Only the mode that depends on it reads the publisher's history.
        Assert.Equal(mode == ReviewBeforePublicationMode.NewPublishers ? 1 : 0, history.Calls);
    }

    [Fact]
    public async Task ExecuteAsync_does_not_ask_the_policy_about_a_listing_that_is_not_a_draft()
    {
        MarketListing listing = CreateReadyListing();
        listing.SubmitForReview(PublishNow);
        var history = new StubPublicationHistory(publishedBefore: false);
        var useCase = new PublishListingUseCase(
            new StubMarketListingRepository(listing),
            new StubPropertyExistenceChecker(exists: true),
            new StubMarketTransactionRunner(),
            new PermissiveCounter(),
            new EmptyAgencyRepository(),
            new EmptyPackageRepository(),
            new FakeTimeProvider(PublishNow),
            new ReviewBeforePublicationPolicy(ReviewBeforePublicationMode.NewPublishers, history));

        Result<ListingStatus> result = await useCase.ExecuteAsync(listing.Id, listing.PublisherUserId);

        Assert.Equal(PublishListingErrors.CannotPublish, result.Error);
        Assert.Equal(ListingStatus.PendingReview, listing.Status);
        Assert.Equal(0, history.Calls);
    }

    [Fact]
    public async Task ExecuteAsync_returns_conflict_when_listing_changes_before_save()
    {
        MarketListing listing = CreateReadyListing();

        var repository =
            new StubMarketListingRepository(
                listing,
                saveAccepted: false);

        var checker =
            new StubPropertyExistenceChecker(exists: true);

        var useCase =
            new PublishListingUseCase(repository, checker, new StubMarketTransactionRunner(), new PermissiveCounter(), new EmptyAgencyRepository(), new EmptyPackageRepository());

        Result result =
            await useCase.ExecuteAsync(
                listing.Id,
                listing.PublisherUserId);

        Assert.True(result.IsFailure);
        Assert.Equal(
            PublishListingErrors.ConcurrentModification,
            result.Error);
        Assert.Equal(
            listing.Version,
            repository.LastExpectedVersion);
        Assert.Same(listing, repository.SavedListing);
    }

    private static MarketListing CreateDraftListing()
    {
        var subjectReference = new ListingSubjectReference(
            Guid.NewGuid(),
            MarketListingSubjectTypes.Property);

        return new MarketListing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            subjectReference);
    }

    private static MarketListing CreateReadyListing()
    {
        MarketListing listing = CreateDraftListing();

        listing.SetContext(
            new ListingContext(
                PublishingRole.Owner,
                TransactionIntent.Sell));

        listing.SetHeadline(
            new ListingHeadline("Property for sale"));

        listing.SetPrice(ListingPrice.OnRequest());

        return listing;
    }

    private sealed class StubMarketListingRepository(
        MarketListing? storedListing,
        bool saveAccepted = true)
        : IMarketListingRepository
    {
        public Guid? LastRequestedId { get; private set; }

        public MarketListing? SavedListing { get; private set; }

        public Task<MarketListing?> FindByIdAsync(
            Guid listingId,
            CancellationToken cancellationToken = default)
        {
            LastRequestedId = listingId;

            MarketListing? result =
                storedListing?.Id == listingId
                    ? storedListing
                    : null;

            return Task.FromResult(result);
        }

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(
            Guid publisherUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>(
                Array.Empty<MarketListing>());

        public Task AddAsync(
            MarketListing listing,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public long? LastExpectedVersion { get; private set; }

        public Task<bool> TrySaveAsync(
            MarketListing listing,
            long expectedVersion,
            CancellationToken cancellationToken = default)
        {
            SavedListing = listing;
            LastExpectedVersion = expectedVersion;

            return Task.FromResult(saveAccepted);
        }
    }

    private sealed class StubPropertyExistenceChecker(bool exists)
        : IPropertyExistenceChecker
    {
        public int CallCount { get; private set; }

        public Guid? LastPropertyId { get; private set; }

        public Task<bool> ExistsAsync(
            Guid propertyId,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            LastPropertyId = propertyId;

            return Task.FromResult(exists);
        }
    }

    private static readonly DateTimeOffset PublishNow = new(2026, 11, 21, 9, 15, 0, TimeSpan.Zero);

    private sealed class StubPublicationHistory(bool publishedBefore) : IPublicationHistory
    {
        public int Calls { get; private set; }

        public Task<bool> HasPublishedAsync(Guid publisherUserId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(publishedBefore);
        }
    }

    private sealed class PermissiveCounter : IActiveListingCounter
    {
        // Counting without holding others off lets publications at the same moment pass the quota.
        public Task<int> CountActiveByPublisherAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("Publishing must hold off the publisher's other publications.");

        public Task<int> HoldAndCountActiveAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }

    private sealed class EmptyAgencyRepository : IAgencyRepository
    {
        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Agency?>(null);

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Agency?>(null);

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class EmptyPackageRepository : IAgencyPackageRepository
    {
        public Task<AgencyPackage?> FindByIdAsync(Guid packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgencyPackage?>(null);

        public Task<AgencyPackage?> FindActiveByAgencyAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgencyPackage?>(null);

        public Task<IReadOnlyList<AgencyPackage>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgencyPackage>>([]);

        public Task<bool> TryAddAsync(AgencyPackage package, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> TrySaveAsync(AgencyPackage package, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
