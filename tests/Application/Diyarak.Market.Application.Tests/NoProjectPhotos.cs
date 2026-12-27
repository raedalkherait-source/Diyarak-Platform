using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;

namespace Diyarak.Market.Application.Tests;

internal sealed class NoProjectPhotos : IProjectPhotoRepository, IContractorPhotoRepository
{
    public Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ListingPhoto>>([]);

    public Task<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>> ListByListingsAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>>(new Dictionary<Guid, IReadOnlyList<ListingPhoto>>());

    public Task<ListingPhoto?> FindAsync(Guid listingId, Guid photoId, CancellationToken cancellationToken = default) =>
        Task.FromResult<ListingPhoto?>(null);

    public Task<bool> TryAddAsync(ListingPhoto photo, CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task DeleteAsync(ListingPhoto photo, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<bool> TryReorderAsync(Guid listingId, IReadOnlyList<Guid> photoIds, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);
}

internal sealed class NoPhotoFiles : IListingPhotoStorage
{
    public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult<Stream?>(null);

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
