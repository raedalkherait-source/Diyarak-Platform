using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

public sealed class UpdateListingUseCase
{
    private readonly IMarketListingRepository _listingRepository;
    private readonly IMarketTransactionRunner _transactionRunner;
    private readonly IPublisherPhoneLookup? _publisherPhoneLookup;
    private readonly TimeProvider? _timeProvider;
    private readonly ListingChangeRecorder? _changes;

    /// <summary>
    /// With <c>timeProvider</c>, editing a Published listing also confirms it is still available
    /// (ADR-0110).
    /// </summary>
    public UpdateListingUseCase(
        IMarketListingRepository listingRepository,
        IMarketTransactionRunner transactionRunner,
        IPublisherPhoneLookup? publisherPhoneLookup = null,
        TimeProvider? timeProvider = null,
        ListingChangeRecorder? changes = null)
    {
        ArgumentNullException.ThrowIfNull(listingRepository);
        ArgumentNullException.ThrowIfNull(transactionRunner);

        _listingRepository = listingRepository;
        _transactionRunner = transactionRunner;
        _publisherPhoneLookup = publisherPhoneLookup;
        _timeProvider = timeProvider;
        _changes = changes;
    }

    public async Task<Result<long>> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        UpdateListingPatch patch,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty)
            return Result.Failure<long>(UpdateListingErrors.InvalidIdentifier);

        if (actorUserId == Guid.Empty)
            return Result.Failure<long>(UpdateListingErrors.InvalidActorIdentifier);

        ArgumentNullException.ThrowIfNull(patch);

        if (patch.ExpectedVersion <= 0 ||
            (patch.UpdateContext && patch.Context is null) ||
            (patch.UpdateHeadline && patch.Headline is null) ||
            (patch.UpdatePrice && patch.Price is null))
        {
            return Result.Failure<long>(UpdateListingErrors.InvalidPatch);
        }

        if (!patch.HasChanges)
            return Result.Failure<long>(UpdateListingErrors.NoChanges);

        return await _transactionRunner.ExecuteAsync(
            async transactionalCancellationToken =>
            {
                MarketListing? listing =
                    await _listingRepository.FindByIdAsync(
                        listingId,
                        transactionalCancellationToken);

                if (listing is null ||
                    listing.PublisherUserId != actorUserId)
                {
                    return Result.Failure<long>(
                        UpdateListingErrors.NotFound);
                }

                if (listing.Version != patch.ExpectedVersion)
                {
                    return Result.Failure<long>(
                        UpdateListingErrors.ConcurrentModification);
                }

                if (!listing.IsEditable)
                {
                    return Result.Failure<long>(
                        UpdateListingErrors.CannotEdit);
                }

                ListingContext? previousContext = listing.Context;
                string? previousHeadline = listing.Headline?.Value;

                if (patch.UpdateContext)
                    listing.SetContext(patch.Context!);

                if (patch.UpdateHeadline)
                    listing.SetHeadline(patch.Headline!);

                ListingDescription? previousDescription = listing.Description;
                if (patch.UpdateDescription)
                    listing.SetDescription(patch.Description);

                if (patch.UpdatePrice)
                    listing.SetPrice(patch.Price!);

                if (patch.UpdateContact && patch.Contact is not null)
                {
                    // Contact is only offered through the publisher's verified phone number.
                    bool hasVerifiedPhone =
                        _publisherPhoneLookup is not null &&
                        await _publisherPhoneLookup.FindVerifiedPhoneAsync(
                            listing.PublisherUserId,
                            transactionalCancellationToken) is not null;

                    if (!hasVerifiedPhone)
                    {
                        return Result.Failure<long>(
                            UpdateListingErrors.ContactPhoneNotVerified);
                    }

                    listing.SetContact(patch.Contact);
                }
                else if (patch.UpdateContact)
                {
                    listing.ClearContact();
                }

                if (patch.UpdateAvailableFromDate)
                {
                    if (patch.AvailableFromDate is null)
                        listing.ClearAvailableFromDate();
                    else
                        listing.SetAvailableFromDate(patch.AvailableFromDate);
                }

                if (_timeProvider is not null && listing.Status == ListingStatus.Published)
                    listing.ConfirmAvailable(_timeProvider.GetUtcNow());

                bool saved =
                    await _listingRepository.TrySaveAsync(
                        listing,
                        patch.ExpectedVersion,
                        transactionalCancellationToken);

                if (!saved)
                {
                    return Result.Failure<long>(
                        UpdateListingErrors.ConcurrentModification);
                }

                if (_changes is not null)
                {
                    bool renamed = listing.Headline?.Value != previousHeadline;
                    await _changes.RecordAsync(
                        listing,
                        (renamed ? ListingChange.Headline : ListingChange.None) |
                        (Equals(listing.Context, previousContext) ? ListingChange.None : ListingChange.Offer) |
                        (Equals(listing.Description, previousDescription) ? ListingChange.None : ListingChange.Description),
                        renamed ? previousHeadline : null,
                        transactionalCancellationToken);
                }

                return Result.Success(checked(patch.ExpectedVersion + 1));
            },
            cancellationToken);
    }
}
