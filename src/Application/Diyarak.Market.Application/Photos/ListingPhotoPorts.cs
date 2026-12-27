using Diyarak.Market.Listing;

namespace Diyarak.Market.Application.Photos;

public interface IListingPhotoRepository
{
    public Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(
        Guid listingId,
        CancellationToken cancellationToken = default);

    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>> ListByListingsAsync(
        IReadOnlyCollection<Guid> listingIds,
        CancellationToken cancellationToken = default);

    public Task<ListingPhoto?> FindAsync(
        Guid listingId,
        Guid photoId,
        CancellationToken cancellationToken = default);

    /// <summary>Records the photo and takes its file out of the deletion queue (ADR-0116).</summary>
    /// <returns><c>false</c> when another photo already occupies the position.</returns>
    public Task<bool> TryAddAsync(
        ListingPhoto photo,
        CancellationToken cancellationToken = default);

    /// <summary>Deletes the photo's row and queues its file for deletion (ADR-0116).</summary>
    public Task DeleteAsync(
        ListingPhoto photo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives the Listing's photos the positions <c>0</c> to <c>n - 1</c> in the order of
    /// <paramref name="photoIds"/> (ADR-0099). Run it inside a transaction.
    /// </summary>
    /// <returns>
    /// <c>false</c> when the Listing's photos are no longer exactly <paramref name="photoIds"/>,
    /// or one of them was changed or deleted meanwhile; nothing is saved then.
    /// </returns>
    public Task<bool> TryReorderAsync(
        Guid listingId,
        IReadOnlyList<Guid> photoIds,
        CancellationToken cancellationToken = default);
}

/// <summary>The photos of off-plan projects, apart from those of listings (ADR-0209).</summary>
public interface IProjectPhotoRepository : IListingPhotoRepository;

/// <summary>The photos of contractors' work, apart from the others (ADR-0215).</summary>
public interface IContractorPhotoRepository : IListingPhotoRepository;

/// <summary>Stores photo binaries by opaque key (local disk, S3-compatible object storage, ...).</summary>
public interface IListingPhotoStorage
{
    public Task SaveAsync(
        string key,
        ReadOnlyMemory<byte> content,
        string contentType,
        CancellationToken cancellationToken = default);

    /// <returns><c>null</c> when no object exists for the key.</returns>
    public Task<Stream?> OpenReadAsync(
        string key,
        CancellationToken cancellationToken = default);

    public Task DeleteAsync(
        string key,
        CancellationToken cancellationToken = default);
}

public sealed record ListingPhotoContent(
    ListingPhoto Photo,
    Stream Content);
