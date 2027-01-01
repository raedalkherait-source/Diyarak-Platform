using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Photos;

/// <summary>What happens to a photo once it is known that the user may do it; the same for listings and projects (ADR-0209).</summary>
internal static class PhotoSteps
{
    internal static async Task<Result<ListingPhoto>> AddAsync(
        IListingPhotoRepository photos,
        IListingPhotoStorage storage,
        IMarketTransactionRunner transactionRunner,
        TimeProvider timeProvider,
        IPhotoFileDeletionStore fileDeletions,
        PhotoFileRemover fileRemover,
        Guid listingId,
        Func<Guid, Guid, ListingPhotoFormat, string> createStorageKey,
        Stream content,
        Guid? requestedId,
        Func<CancellationToken, Task>? beforeAdding,
        long? fingerprint,
        CancellationToken cancellationToken)
    {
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
            createStorageKey(listingId, fileId, format),
            format,
            sanitized.Length,
            position,
            timeProvider.GetUtcNow(),
            fingerprint);

        // Recording the photo takes the file out of the queue again. If the upload stops before that, as
        // when the phone loses its connection, the file is deleted later (ADR-0116).
        await fileDeletions.AddAsync(photo.StorageKey, photo.UploadedAt, cancellationToken);
        await storage.SaveAsync(photo.StorageKey, sanitized, format.ToContentType(), cancellationToken);

        if (beforeAdding is not null)
            await beforeAdding(cancellationToken);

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

    internal static async Task<Result> DeleteAsync(
        IListingPhotoRepository photos,
        PhotoFileRemover fileRemover,
        IMarketTransactionRunner transactionRunner,
        Guid listingId,
        Guid photoId,
        CancellationToken cancellationToken)
    {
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

    internal static async Task<Result<ListingPhotoContent>> ReadAsync(
        IListingPhotoRepository photos,
        IListingPhotoStorage storage,
        Guid listingId,
        Guid photoId,
        CancellationToken cancellationToken)
    {
        ListingPhoto? photo = await photos.FindAsync(listingId, photoId, cancellationToken);

        if (photo is null)
            return Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound);

        Stream? content = await storage.OpenReadAsync(photo.StorageKey, cancellationToken);

        return content is null
            ? Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound)
            : Result.Success(new ListingPhotoContent(photo, content));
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
