using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Tests;

/// <summary>Copies are found by the database, and tested there.</summary>
internal sealed class NoPhotoCopies : IPhotoCopyStore
{
    public Task<IReadOnlyList<PhotoCopy>> ListCopiesAsync(Guid listingId, int limit, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PhotoCopy>>([]);

    public Task<IReadOnlyList<StoppedPhotoUse>> ListStoppedAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoppedPhotoUse>>([]);

    public Task<IReadOnlyList<OwnPhotoCopy>> ListOwnAsync(IReadOnlyCollection<Guid> listingIds, bool onlyTakenDown = false, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OwnPhotoCopy>>([]);
}

internal sealed class NoPagePhotoCopies : IContractorPhotoCopyStore, IProjectPhotoCopyStore
{
    public Task<IReadOnlyList<PagePhotoCopy>> ListCopiesAsync(IReadOnlyCollection<Guid> pageIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PagePhotoCopy>>([]);

    public Task<IReadOnlyList<StoppedPagePhoto>> ListStoppedAsync(IReadOnlyCollection<Guid> pageIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoppedPagePhoto>>([]);

    public Task<bool> WasStoppedAsync(long fingerprint, Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
