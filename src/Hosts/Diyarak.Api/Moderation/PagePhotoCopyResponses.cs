using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Moderation;

/// <summary>What moderators read about the photos of contractors and projects (ADR-0327, ADR-0328).</summary>
internal sealed class PagePhotoCopyResponses
{
    private const int MaximumShown = 10;

    private readonly ILookup<Guid, PagePhotoCopy> _copies;
    private readonly ILookup<Guid, StoppedPagePhoto> _stopped;

    private PagePhotoCopyResponses(IReadOnlyList<PagePhotoCopy> copies, IReadOnlyList<StoppedPagePhoto> stopped)
    {
        _copies = copies.ToLookup(copy => copy.PageId);
        _stopped = stopped.ToLookup(use => use.PageId);
    }

    internal static async Task<PagePhotoCopyResponses> ReadAsync(IPagePhotoCopyStore store, IEnumerable<Guid> pageIds, CancellationToken cancellationToken)
    {
        Guid[] ids = [.. pageIds];
        return new PagePhotoCopyResponses(await store.ListCopiesAsync(ids, cancellationToken), await store.ListStoppedAsync(ids, cancellationToken));
    }

    internal IReadOnlyList<PageCopyResponse> CopiesOf(Guid pageId) =>
        [.. _copies[pageId].Take(MaximumShown).Select(copy => new PageCopyResponse(copy.OtherId, copy.Name, copy.IsPublished, copy.Photos))];

    internal IReadOnlyList<ModerationEndpointRouteBuilderExtensions.StoppedPhotoResponse> StoppedOf(Guid pageId) =>
        [.. _stopped[pageId].Select(use => new ModerationEndpointRouteBuilderExtensions.StoppedPhotoResponse(use.StoppedUserId, use.StoppedEmail))];

    /// <summary>A page of somebody else with the same photos.</summary>
    internal sealed record PageCopyResponse(Guid PageId, string Name, bool IsPublished, int Photos);
}
