namespace Diyarak.Market.Application.Statistics;

/// <summary>
/// Counts who asks for the number of a project or a contractor, as for listings (ADR-0330). The counters are those of
/// listings (ADR-0067); the identifier is that of the project or contractor.
/// </summary>
public sealed class NumberRequestCounter(IListingStatisticsStore statistics, TimeProvider timeProvider)
{
    /// <summary>The period that owners see.</summary>
    public const int Days = 30;

    /// <summary>An owner who tries the button of their own page is not counted.</summary>
    public Task CountAsync(Guid pageId, Guid ownerUserId, Guid? visitorUserId, CancellationToken cancellationToken = default) =>
        ownerUserId == visitorUserId
            ? Task.CompletedTask
            : statistics.IncrementAsync(pageId, StatisticsCalendar.Today(timeProvider.GetUtcNow()), ListingStatistic.ContactReveal, cancellationToken);

    /// <summary>The requests of the last days; a page that nobody asked at is left out.</summary>
    public async Task<IReadOnlyDictionary<Guid, int>> SumAsync(IReadOnlyCollection<Guid> pageIds, CancellationToken cancellationToken = default) =>
        pageIds.Count == 0
            ? new Dictionary<Guid, int>()
            : (await statistics.SumAsync(pageIds, StatisticsCalendar.Today(timeProvider.GetUtcNow()).AddDays(1 - Days), cancellationToken))
                .ToDictionary(totals => totals.ListingId, totals => totals.ContactReveals);
}
