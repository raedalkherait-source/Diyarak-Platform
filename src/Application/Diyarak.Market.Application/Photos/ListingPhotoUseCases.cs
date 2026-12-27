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
    // The sender chooses requestedId, and sends the same one with each attempt, so that a photo whose
    // answer was lost is not added twice (ADR-0146).
    public async Task<Result<ListingPhoto>> ExecuteAsync(
        Guid listingId,
        Guid actorUserId,
        Stream content,
        Guid? requestedId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (requestedId == Guid.Empty)
            return Result.Failure<ListingPhoto>(ListingPhotoErrors.InvalidIdentifier);

        Result<MarketListing> owned = await ListingPhotoAccess.LoadOwnedEditableAsync(
            listings, listingId, actorUserId, cancellationToken);

        if (!owned.IsSuccess)
            return Result.Failure<ListingPhoto>(owned.Error);

        IReadOnlyList<ListingPhoto> existing =
            await photos.ListByListingAsync(listingId, cancellationToken);

        if (existing.FirstOrDefault(photo => photo.Id == requestedId) is { } alreadyAdded)
            return Result.Success(alreadyAdded);

        if (existing.Count >= ListingPhoto.MaximumPhotosPerListing)
            return Result.Failure<ListingPhoto>(ListingPhotoErrors.LimitReached);

        byte[]? raw = await ReadBoundedAsync(content, ListingPhoto.MaximumSizeBytes, cancellationToken);

        if (raw is null)
            return Result.Failure<ListingPhoto>(ListingPhotoErrors.TooLarge);

        if (raw.Length == 0)
            return Result.Failure<ListingPhoto>(ListingPhotoErrors.Empty);

        switch (ListingPhotoSanitizer.Sanitize(raw, out ListingPhotoFormat format, out byte[] sanitized))
        {
            case ListingPhotoSanitizeStatus.UnsupportedFormat:
                return Result.Failure<ListingPhoto>(ListingPhotoErrors.UnsupportedFormat);
            case ListingPhotoSanitizeStatus.Malformed:
                return Result.Failure<ListingPhoto>(ListingPhotoErrors.InvalidImage);
            case ListingPhotoSanitizeStatus.TooManyPixels:
                return Result.Failure<ListingPhoto>(ListingPhotoErrors.TooManyPixels);
        }

        // Each attempt has a file of its own: one that fails removes its file, never that of another attempt.
        Guid fileId = Guid.NewGuid();
        Guid photoId = requestedId ?? fileId;
        int position = existing.Count == 0 ? 0 : existing.Max(photo => photo.Position) + 1;

        if (position >= ListingPhoto.MaximumPhotosPerListing)
        {
            // Deletions before ADR-0099 left gaps: close them so the photo fits after the others.
            Result compacted = await ListingPhotoOrder.ApplyAsync(
                photos, transactionRunner, listingId, [.. existing.Select(photo => photo.Id)], cancellationToken);

            if (!compacted.IsSuccess)
                return Result.Failure<ListingPhoto>(ListingPhotoErrors.ConcurrentModification);

            position = existing.Count;
        }

        var photo = new ListingPhoto(
            photoId,
            listingId,
            ListingPhoto.CreateStorageKey(listingId, fileId, format),
            format,
            sanitized.Length,
            position,
            timeProvider.GetUtcNow());

        // Recording the photo takes the file out of the queue again. If the upload stops before that, as
        // when the phone loses its connection, the file is deleted later (ADR-0116).
        await fileDeletions.AddAsync(photo.StorageKey, photo.UploadedAt, cancellationToken);
        await storage.SaveAsync(photo.StorageKey, sanitized, format.ToContentType(), cancellationToken);

        // Before the photo is added, so that none is ever public without moderators hearing of it (ADR-0204).
        if (changes is not null)
            await changes.RecordAsync(owned.Value, ListingChange.Photos, null, cancellationToken);

        if (!await photos.TryAddAsync(photo, cancellationToken))
        {
            await fileRemover.RemoveAsync([photo.StorageKey]);

            // Another attempt with the same photo may have been faster.
            return await photos.FindAsync(listingId, photoId, cancellationToken) is { } added
                ? Result.Success(added)
                : Result.Failure<ListingPhoto>(ListingPhotoErrors.ConcurrentModification);
        }

        return Result.Success(photo);
    }

    /// <returns><c>null</c> when the stream is longer than <paramref name="maximumBytes"/>.</returns>
    private static async Task<byte[]?> ReadBoundedAsync(
        Stream content,
        long maximumBytes,
        CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[81920];

        while (true)
        {
            int read = await content.ReadAsync(chunk, cancellationToken);

            if (read == 0)
                return buffer.ToArray();

            if (buffer.Length + read > maximumBytes)
                return null;

            buffer.Write(chunk, 0, read);
        }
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

        ListingPhoto? photo = await photos.FindAsync(listingId, photoId, cancellationToken);

        if (photo is null)
            return Result.Failure(ListingPhotoErrors.PhotoNotFound);

        await photos.DeleteAsync(photo, cancellationToken);
        await fileRemover.RemoveAsync([photo.StorageKey]);

        // Close the gap so the next photo becomes the cover and positions stay contiguous. If a
        // change elsewhere wins the race, the gap stays until the next reorder or upload.
        IReadOnlyList<ListingPhoto> remaining = await photos.ListByListingAsync(listingId, cancellationToken);

        if (remaining.Where((candidate, index) => candidate.Position != index).Any())
        {
            await ListingPhotoOrder.ApplyAsync(
                photos, transactionRunner, listingId, [.. remaining.Select(candidate => candidate.Id)], cancellationToken);
        }

        return Result.Success();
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
        if (photoIds is null ||
            photoIds.Count == 0 ||
            photoIds.Count > ListingPhoto.MaximumPhotosPerListing ||
            photoIds.Contains(Guid.Empty) ||
            photoIds.Distinct().Count() != photoIds.Count)
        {
            return Result.Failure(ListingPhotoErrors.InvalidOrder);
        }

        Result<MarketListing> owned = await ListingPhotoAccess.LoadOwnedEditableAsync(
            listings, listingId, actorUserId, cancellationToken);

        return owned.IsSuccess
            ? await ListingPhotoOrder.ApplyAsync(photos, transactionRunner, listingId, photoIds, cancellationToken)
            : Result.Failure(owned.Error);
    }
}

internal static class ListingPhotoOrder
{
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

        ListingPhoto? photo = await photos.FindAsync(listingId, photoId, cancellationToken);

        if (photo is null)
            return Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound);

        Stream? content = await storage.OpenReadAsync(photo.StorageKey, cancellationToken);

        return content is null
            ? Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound)
            : Result.Success(new ListingPhotoContent(photo, content));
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
