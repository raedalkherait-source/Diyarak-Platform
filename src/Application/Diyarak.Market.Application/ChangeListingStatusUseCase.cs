using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

public enum ListingStatusChange
{
    Pause = 1,
    Resume = 2,
    Close = 3,

    /// <summary>Takes a listing waiting for review back to Draft (ADR-0109).</summary>
    Withdraw = 4,

    /// <summary>Confirms a Published listing is still available (ADR-0110).</summary>
    Confirm = 5,
}

public static class ChangeListingStatusErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation(
            "market.listing_status.invalid_request",
            "The Listing identifier, actor and requested change must be valid; closing requires a reason.");

    public static Error NotFound { get; } =
        Error.NotFound(
            "market.listing_status.not_found",
            "The Listing does not exist.");

    public static Error InvalidTransition { get; } =
        Error.Conflict(
            "market.listing_status.invalid_transition",
            "The Listing cannot make this status change from its current status.");

    public static Error ConcurrentModification { get; } =
        Error.Conflict(
            "market.listing_status.concurrent_modification",
            "The Listing changed while the status change was being applied.");
}

/// <summary>
/// Pauses, resumes or closes a Listing owned by the actor, withdraws it from review, or confirms it is
/// still available.
/// </summary>
public sealed class ChangeListingStatusUseCase
{
    private readonly IMarketListingRepository _listingRepository;
    private readonly IMarketTransactionRunner _transactionRunner;
    private readonly TimeProvider _timeProvider;
    private readonly IPublishingStopStore? _stops;

    public ChangeListingStatusUseCase(
        IMarketListingRepository listingRepository,
        IMarketTransactionRunner transactionRunner,
        TimeProvider timeProvider,
        IPublishingStopStore? stops = null)
    {
        ArgumentNullException.ThrowIfNull(listingRepository);
        ArgumentNullException.ThrowIfNull(transactionRunner);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _listingRepository = listingRepository;
        _transactionRunner = transactionRunner;
        _timeProvider = timeProvider;
        _stops = stops;
    }

    /// <returns>The Listing's new version.</returns>
    public async Task<Result<long>> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        ListingStatusChange change,
        ListingClosureReason? closureReason = null,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty ||
            actorUserId == Guid.Empty ||
            !Enum.IsDefined(change) ||
            (change == ListingStatusChange.Close) != closureReason.HasValue ||
            (closureReason is { } reason && !Enum.IsDefined(reason)))
        {
            return Result.Failure<long>(ChangeListingStatusErrors.InvalidRequest);
        }

        return await _transactionRunner.ExecuteAsync(
            async transactionalCancellationToken =>
            {
                MarketListing? listing =
                    await _listingRepository.FindByIdAsync(listingId, transactionalCancellationToken);

                // Missing and non-owned Listings are indistinguishable (ADR-0023).
                if (listing is null || listing.PublisherUserId != actorUserId)
                    return Result.Failure<long>(ChangeListingStatusErrors.NotFound);

                // The stop took down what was paused; this is for one that was paused at the same moment (ADR-0310).
                if (change == ListingStatusChange.Resume && _stops is not null && await _stops.FindAsync(actorUserId, transactionalCancellationToken) is not null)
                    return Result.Failure<long>(PublishingStopErrors.Stopped);

                long expectedVersion = listing.Version;

                try
                {
                    switch (change)
                    {
                        case ListingStatusChange.Pause:
                            listing.Pause();
                            break;
                        case ListingStatusChange.Resume:
                            // Resuming also confirms the listing is still available (ADR-0110).
                            listing.Resume(_timeProvider.GetUtcNow());
                            break;
                        case ListingStatusChange.Close:
                            listing.Close(closureReason!.Value, _timeProvider.GetUtcNow());
                            break;
                        case ListingStatusChange.Withdraw:
                            listing.WithdrawFromReview();
                            break;
                        case ListingStatusChange.Confirm:
                            listing.ConfirmAvailable(_timeProvider.GetUtcNow());
                            break;
                    }
                }
                catch (InvalidOperationException)
                {
                    return Result.Failure<long>(ChangeListingStatusErrors.InvalidTransition);
                }

                bool saved = await _listingRepository.TrySaveAsync(
                    listing,
                    expectedVersion,
                    transactionalCancellationToken);

                return saved
                    ? Result.Success(checked(expectedVersion + 1))
                    : Result.Failure<long>(ChangeListingStatusErrors.ConcurrentModification);
            },
            cancellationToken);
    }
}
