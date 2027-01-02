namespace Diyarak.Market.Application.Moderation;

/// <summary>A page of somebody else with the same photos as the one that moderators look at (ADR-0327, ADR-0328).</summary>
/// <param name="PageId">The contractor or project that was asked about.</param>
/// <param name="OtherId">The other one.</param>
/// <param name="Name">Its name; for a project with that of its agency.</param>
/// <param name="IsPublished">Whether it is published. Drafts that were never sent in are not among them.</param>
/// <param name="Photos">How many photos of the page asked about it has, too.</param>
public sealed record PagePhotoCopy(Guid PageId, Guid OtherId, string Name, bool IsPublished, int Photos);

/// <summary>A page with a photo that a stopped account had when it was stopped.</summary>
/// <param name="PageId">The contractor or project.</param>
/// <param name="StoppedUserId">The stopped account.</param>
/// <param name="StoppedEmail">The email address of that one.</param>
public sealed record StoppedPagePhoto(Guid PageId, Guid StoppedUserId, string? StoppedEmail);

/// <summary>Finds photos of pages that look the same, by their fingerprints, as for listings (ADR-0313).</summary>
public interface IPagePhotoCopyStore
{
    /// <summary>For each page, those with the most photos first.</summary>
    public Task<IReadOnlyList<PagePhotoCopy>> ListCopiesAsync(IReadOnlyCollection<Guid> pageIds, CancellationToken cancellationToken = default);

    /// <summary>Which of the pages have photos of accounts that are stopped now, other than their own owner.</summary>
    public Task<IReadOnlyList<StoppedPagePhoto>> ListStoppedAsync(IReadOnlyCollection<Guid> pageIds, CancellationToken cancellationToken = default);

    /// <summary>Whether another account that is stopped now had a photo that looks like this one.</summary>
    public Task<bool> WasStoppedAsync(long fingerprint, Guid ownerUserId, CancellationToken cancellationToken = default);
}

/// <summary>Photos of contractors' work (ADR-0327).</summary>
public interface IContractorPhotoCopyStore : IPagePhotoCopyStore;

/// <summary>Photos of projects (ADR-0328). Those of two projects of one agency are no copies.</summary>
public interface IProjectPhotoCopyStore : IPagePhotoCopyStore;
