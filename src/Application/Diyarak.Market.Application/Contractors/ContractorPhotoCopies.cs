namespace Diyarak.Market.Application.Contractors;

/// <summary>Another contractor's profile with the same photos as the one that moderators look at (ADR-0327).</summary>
/// <param name="ContractorId">The profile that was asked about.</param>
/// <param name="OtherId">The other one.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsPublished">Whether visitors see it. Drafts that were never sent in are not among them.</param>
/// <param name="Photos">How many photos of the profile asked about it has, too.</param>
public sealed record ContractorPhotoCopy(Guid ContractorId, Guid OtherId, string Name, bool IsPublished, int Photos);

/// <summary>A profile with a photo that a stopped account had when it was stopped.</summary>
/// <param name="ContractorId">The profile.</param>
/// <param name="StoppedUserId">The stopped account.</param>
/// <param name="StoppedEmail">The email address of that one.</param>
public sealed record StoppedContractorPhoto(Guid ContractorId, Guid StoppedUserId, string? StoppedEmail);

/// <summary>Finds photos of contractors' work that look the same, by their fingerprints, as for listings (ADR-0313, ADR-0327).</summary>
public interface IContractorPhotoCopyStore
{
    /// <summary>For each profile, those with the most photos first.</summary>
    public Task<IReadOnlyList<ContractorPhotoCopy>> ListCopiesAsync(IReadOnlyCollection<Guid> contractorIds, CancellationToken cancellationToken = default);

    /// <summary>Which of the profiles have photos of accounts that are stopped now, other than their own owner.</summary>
    public Task<IReadOnlyList<StoppedContractorPhoto>> ListStoppedAsync(IReadOnlyCollection<Guid> contractorIds, CancellationToken cancellationToken = default);

    /// <summary>Whether another account that is stopped now had a photo that looks like this one.</summary>
    public Task<bool> WasStoppedAsync(long fingerprint, Guid ownerUserId, CancellationToken cancellationToken = default);
}
