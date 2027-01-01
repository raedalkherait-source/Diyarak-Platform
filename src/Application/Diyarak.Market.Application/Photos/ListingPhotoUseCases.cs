using System.Diagnostics.CodeAnalysis;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Photos;

public sealed class UploadListingPhotoUseCase(
    IMarketListingRepository listings,
    IListingPhotoRepository photos,
    IListingPhotoStorage storage,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider,
    IPhotoFileDeletionStore fileDeletions,
    PhotoFileRemover fileRemover,
    ListingChangeRecorder? changes = null)
{
    // The fingerprint is what the sender makes of the photo, to find copies of it (ADR-0313).
    // The sender chooses requestedId, and sends the same one with each attempt, so that a photo whose
    // answer was lost is not added twice (ADR-0146).
    public async Task<Result<ListingPhoto>> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        Stream content,
        Guid? requestedId = null,
        long? fingerprint = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (requestedId == Guid.Empty)
            return Result.Failure<ListingPhoto>(ListingPhotoErrors.InvalidIdentifier);

        Result<MarketListing> owned = await ListingPhotoAccess.LoadOwnedEditableAsync(
            listings, listingId, actorUserId, cancellationToken);

        if (!owned.IsSuccess)
            return Result.Failure<ListingPhoto>(owned.Error);

        // Before the photo is added, so that none is ever public without moderators hearing of it (ADR-0204).
        Result<ListingPhoto> added = await PhotoSteps.AddAsync(
            photos, storage, transactionRunner, timeProvider, fileDeletions, fileRemover,
            listingId,
            ListingPhoto.CreateStorageKey,
            content,
            requestedId,
            changes is null ? null : token => changes.RecordAsync(owned.Value, ListingChange.Photos, null, token),
            fingerprint,
            cancellationToken);

        // Only the saved photo can be compared. When this fails, the sender tries again with the same id.
        if (added.IsSuccess && fingerprint is not null && changes is not null)
            await changes.RecordCopiedPhotosAsync(owned.Value, cancellationToken);

        return added;
    }
}

public sealed class ListListingPhotosUseCase(
    IMarketListingRepository listings,
    IListingPhotoRepository photos)
{
    public async Task<Result<IReadOnlyList<ListingPhoto>>> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        Result<MarketListing> owned = await ListingPhotoAccess.LoadOwnedAsync(
            listings, listingId, actorUserId, cancellationToken);

        return owned.IsSuccess
            ? Result.Success(await photos.ListByListingAsync(listingId, cancellationToken))
            : Result.Failure<IReadOnlyList<ListingPhoto>>(owned.Error);
    }
}

public sealed class DeleteListingPhotoUseCase(
    IMarketListingRepository listings,
    IListingPhotoRepository photos,
    PhotoFileRemover fileRemover,
    IMarketTransactionRunner transactionRunner)
{
    public async Task<Result> ExecuteAsync(
        Guid listingId,
        Guid photoId,
        Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        if (photoId == Guid.Empty)
            return Result.Failure(ListingPhotoErrors.InvalidIdentifier);

        Result<MarketListing> owned = await ListingPhotoAccess.LoadOwnedEditableAsync(
            listings, listingId, actorUserId, cancellationToken);

        if (!owned.IsSuccess)
            return Result.Failure(owned.Error);

        return await PhotoSteps.DeleteAsync(photos, fileRemover, transactionRunner, listingId, photoId, cancellationToken);
    }
}

/// <summary>Puts a Listing's photos in the owner's order; the first becomes the cover (ADR-0099).</summary>
public sealed class ReorderListingPhotosUseCase(
    IMarketListingRepository listings,
    IListingPhotoRepository photos,
    IMarketTransactionRunner transactionRunner)
{
    /// <param name="listingId">The Listing whose photos are reordered.</param>
    /// <param name="actorUserId">The signed-in user; only the publisher may reorder.</param>
    /// <param name="photoIds">Every photo of the Listing, once each, in the new order.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<Result> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        IReadOnlyList<Guid>? photoIds,
        CancellationToken cancellationToken = default)
    {
        if (!ListingPhotoOrder.IsValid(photoIds))
            return Result.Failure(ListingPhotoErrors.InvalidOrder);

        Result<MarketListing> owned = await ListingPhotoAccess.LoadOwnedEditableAsync(
            listings, listingId, actorUserId, cancellationToken);

        return owned.IsSuccess
            ? await ListingPhotoOrder.ApplyAsync(photos, transactionRunner, listingId, photoIds, cancellationToken)
            : Result.Failure(owned.Error);
    }
}

internal static class ListingPhotoOrder
{
    internal static bool IsValid([NotNullWhen(true)] IReadOnlyList<Guid>? photoIds) =>
        photoIds is { Count: > 0 and <= ListingPhoto.MaximumPhotosPerListing } &&
        !photoIds.Contains(Guid.Empty) &&
        photoIds.Distinct().Count() == photoIds.Count;

    internal static Task<Result> ApplyAsync(
        IListingPhotoRepository photos,
        IMarketTransactionRunner transactionRunner,
        Guid listingId,
        IReadOnlyList<Guid> photoIds,
        CancellationToken cancellationToken) =>
        transactionRunner.ExecuteAsync(
            async token => await photos.TryReorderAsync(listingId, photoIds, token)
                ? Result.Success()
                : Result.Failure(ListingPhotoErrors.OrderOutdated),
            cancellationToken);
}

/// <summary>
/// Loads photo content for the Listing owner or a moderator (any status), or for anyone when
/// Published.
/// </summary>
public sealed class GetListingPhotoContentUseCase(
    IMarketListingRepository listings,
    IListingPhotoRepository photos,
    IListingPhotoStorage storage)
{
    public Task<Result<ListingPhotoContent>> ExecuteForOwnerAsync(
        Guid listingId,
        Guid photoId,
        Guid actorUserId,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(listingId, photoId, actorUserId, cancellationToken);

    public Task<Result<ListingPhotoContent>> ExecutePublicAsync(
        Guid listingId,
        Guid photoId,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(listingId, photoId, actorUserId: null, cancellationToken);

    /// <summary>For a moderator reviewing a listing; the caller has checked the moderator role (ADR-0091).</summary>
    public Task<Result<ListingPhotoContent>> ExecuteForModeratorAsync(
        Guid listingId,
        Guid photoId,
        CancellationToken cancellationToken = default) =>
        ExecuteAsync(listingId, photoId, actorUserId: null, cancellationToken, anyStatus: true);

    private async Task<Result<ListingPhotoContent>> ExecuteAsync(
        Guid listingId,
        Guid photoId,
        Guid? actorUserId,
        CancellationToken cancellationToken,
        bool anyStatus = false)
    {
        if (listingId == Guid.Empty || photoId == Guid.Empty || actorUserId == Guid.Empty)
            return Result.Failure<ListingPhotoContent>(ListingPhotoErrors.InvalidIdentifier);

        MarketListing? listing = await listings.FindByIdAsync(listingId, cancellationToken);

        bool visible = listing is not null &&
            (anyStatus ||
             (actorUserId is { } actor
                 ? listing.PublisherUserId == actor
                 : listing.IsPubliclyVisible));

        if (!visible)
            return Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound);

        return await PhotoSteps.ReadAsync(photos, storage, listingId, photoId, cancellationToken);
    }
}

internal static class ListingPhotoAccess
{
    internal static async Task<Result<MarketListing>> LoadOwnedAsync(
        IMarketListingRepository listings,
        Guid listingId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        if (listingId == Guid.Empty || actorUserId == Guid.Empty)
            return Result.Failure<MarketListing>(ListingPhotoErrors.InvalidIdentifier);

        MarketListing? listing = await listings.FindByIdAsync(listingId, cancellationToken);

        // Missing and non-owned Listings are indistinguishable (ADR-0023).
        return listing is null || listing.PublisherUserId != actorUserId
            ? Result.Failure<MarketListing>(ListingPhotoErrors.ListingNotFound)
            : Result.Success(listing);
    }

    internal static async Task<Result<MarketListing>> LoadOwnedEditableAsync(
        IMarketListingRepository listings,
        Guid listingId,
        Guid actorUserId,
        CancellationToken cancellationToken)
    {
        Result<MarketListing> owned = await LoadOwnedAsync(listings, listingId, actorUserId, cancellationToken);

        return owned.IsSuccess && !owned.Value.IsEditable
            ? Result.Failure<MarketListing>(ListingPhotoErrors.ListingNotEditable)
            : owned;
    }
}
