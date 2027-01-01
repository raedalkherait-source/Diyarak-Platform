using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

public sealed class PublishListingUseCase
{
    private readonly IMarketListingRepository _listingRepository;
    private readonly IPropertyExistenceChecker _propertyExistenceChecker;
    private readonly IMarketTransactionRunner _transactionRunner;
    private readonly IActiveListingCounter _activeListingCounter;
    private readonly IAgencyRepository _agencies;
    private readonly IAgencyPackageRepository _packages;
    private readonly TimeProvider _timeProvider;
    private readonly ReviewBeforePublicationPolicy? _reviewPolicy;
    private readonly IPublishingStopStore? _stops;

    /// <summary>
    /// Without <c>reviewPolicy</c>, every ready draft is published at once; with it, some go to the
    /// moderators first (ADR-0108). With <c>stops</c>, accounts that moderators stopped publish nothing (ADR-0310).
    /// </summary>
    public PublishListingUseCase(
        IMarketListingRepository listingRepository,
        IPropertyExistenceChecker propertyExistenceChecker,
        IMarketTransactionRunner transactionRunner,
        IActiveListingCounter activeListingCounter,
        IAgencyRepository agencies,
        IAgencyPackageRepository packages,
        TimeProvider? timeProvider = null,
        ReviewBeforePublicationPolicy? reviewPolicy = null,
        IPublishingStopStore? stops = null)
    {
        ArgumentNullException.ThrowIfNull(listingRepository);
        ArgumentNullException.ThrowIfNull(propertyExistenceChecker);
        ArgumentNullException.ThrowIfNull(transactionRunner);
        ArgumentNullException.ThrowIfNull(activeListingCounter);
        ArgumentNullException.ThrowIfNull(agencies);
        ArgumentNullException.ThrowIfNull(packages);

        _listingRepository = listingRepository;
        _propertyExistenceChecker = propertyExistenceChecker;
        _transactionRunner = transactionRunner;
        _activeListingCounter = activeListingCounter;
        _agencies = agencies;
        _packages = packages;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _reviewPolicy = reviewPolicy;
        _stops = stops;
    }

    /// <returns>
    /// The listing's new status: <see cref="ListingStatus.Published"/>, or
    /// <see cref="ListingStatus.PendingReview"/> when it waits for a moderator first.
    /// </returns>
    public async Task<Result<ListingStatus>> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty)
        {
            return Result.Failure<ListingStatus>(
                PublishListingErrors.InvalidIdentifier);
        }

        if (actorUserId == Guid.Empty)
        {
            return Result.Failure<ListingStatus>(
                PublishListingErrors.InvalidActorIdentifier);
        }

        return await _transactionRunner.ExecuteAsync(
            async transactionalCancellationToken =>
            {
                MarketListing? listing =
                    await _listingRepository.FindByIdAsync(
                        listingId,
                        transactionalCancellationToken);

                if (listing is null)
                {
                    return Result.Failure<ListingStatus>(
                        PublishListingErrors.NotFound);
                }

                if (listing.PublisherUserId != actorUserId)
                {
                    return Result.Failure<ListingStatus>(
                        PublishListingErrors.NotFound);
                }

                bool propertyExists =
                    await _propertyExistenceChecker.ExistsAsync(
                        listing.SubjectReference.SubjectId,
                        transactionalCancellationToken);

                if (!propertyExists)
                {
                    return Result.Failure<ListingStatus>(
                        PublishListingErrors.PropertyNotFound);
                }

                int activeCount = await _activeListingCounter
                    .HoldAndCountActiveAsync(actorUserId, transactionalCancellationToken);

                // After the line above, which waits for moderators who are stopping the account now.
                if (_stops is not null && await _stops.FindAsync(actorUserId, transactionalCancellationToken) is not null)
                    return Result.Failure<ListingStatus>(PublishingStopErrors.Stopped);

                int quota = await ResolveQuotaAsync(actorUserId, transactionalCancellationToken);

                if (activeCount >= quota)
                {
                    return Result.Failure<ListingStatus>(
                        PublishListingErrors.QuotaExceeded);
                }

                long expectedVersion = listing.Version;

                DateTimeOffset now = _timeProvider.GetUtcNow();

                // Only a draft can be sent for review, so other statuses fail below either way.
                bool review = listing.Status == ListingStatus.Draft &&
                    _reviewPolicy is not null &&
                    await _reviewPolicy.RequiresReviewAsync(actorUserId, listing.Id, transactionalCancellationToken);

                try
                {
                    if (review)
                        listing.SubmitForReview(now);
                    else
                        listing.Publish(now);
                }
                catch (InvalidOperationException)
                {
                    return Result.Failure<ListingStatus>(
                        PublishListingErrors.CannotPublish);
                }

                bool saved =
                    await _listingRepository.TrySaveAsync(
                        listing,
                        expectedVersion,
                        transactionalCancellationToken);

                if (!saved)
                {
                    return Result.Failure<ListingStatus>(
                        PublishListingErrors.ConcurrentModification);
                }

                return Result.Success(listing.Status);
            },
            cancellationToken);
    }

    private async Task<int> ResolveQuotaAsync(Guid userId, CancellationToken cancellationToken)
    {
        Agency? agency = await _agencies.FindByOwnerAsync(userId, cancellationToken);
        if (agency is null)
            return AgencyPackage.DefaultFreeQuota;

        AgencyPackage? activePackage = await _packages
            .FindActiveByAgencyAsync(agency.Id, _timeProvider.GetUtcNow(), cancellationToken);

        return activePackage?.ListingQuota ?? AgencyPackage.DefaultFreeQuota;
    }
}
