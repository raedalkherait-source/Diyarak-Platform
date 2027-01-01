using System.Collections.Concurrent;
using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api;

/// <summary>
/// Which background work failed how often in a row since this server started, for the review panel (ADR-0306). Each worker reports
/// every run that ends. One that waits, as for the mailbox or outside its hours, reports nothing.
/// </summary>
internal sealed class BackgroundWorkRuns(TimeProvider timeProvider) : IBackgroundWorkState
{
    private readonly ConcurrentDictionary<string, FailingWork> _failing = new(StringComparer.Ordinal);

    public void Succeeded(string work) => _failing.TryRemove(work, out _);

    public void Failed(string work)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        _failing.AddOrUpdate(work, name => new FailingWork(name, 1, now), (_, failing) => failing with { Failures = failing.Failures + 1 });
    }

    public IReadOnlyList<FailingWork> Read() =>
        [.. _failing.Values.OrderBy(failing => failing.Since).ThenBy(failing => failing.Name, StringComparer.Ordinal)];
}
