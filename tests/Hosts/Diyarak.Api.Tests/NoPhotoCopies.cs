using Diyarak.Market.Application.Contractors;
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

internal sealed class NoContractorPhotoCopies : IContractorPhotoCopyStore
{
    public Task<IReadOnlyList<ContractorPhotoCopy>> ListCopiesAsync(IReadOnlyCollection<Guid> contractorIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ContractorPhotoCopy>>([]);

    public Task<IReadOnlyList<StoppedContractorPhoto>> ListStoppedAsync(IReadOnlyCollection<Guid> contractorIds, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoppedContractorPhoto>>([]);

    public Task<bool> WasStoppedAsync(long fingerprint, Guid ownerUserId, CancellationToken cancellationToken = default) => Task.FromResult(false);
}
