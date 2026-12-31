using Diyarak.Market.Application.Moderation;

namespace Diyarak.Market.Application.Tests;

/// <summary>Keeps notices in a list, merging decisions the way the PostgreSQL outbox does.</summary>
internal sealed class InMemoryOwnerNoticeOutbox : IOwnerNoticeOutbox
{
    public List<Item> Items { get; } = [];

    /// <summary>Runs just before a notice is completed, to simulate a decision arriving meanwhile.</summary>
    public Action<OwnerNotice>? BeforeComplete { get; set; }

    public IEnumerable<Item> Waiting => Items.Where(item => item.ProcessedAt is null);

    public Task RecordAsync(Guid subjectId, OwnerNoticeKind decision, DateTimeOffset recordedAt, CancellationToken cancellationToken = default)
    {
        Item? waiting = Waiting.SingleOrDefault(item => item.SubjectId == subjectId);
        OwnerNoticeKind? merged = OwnerNoticeRules.Merge(waiting?.Kind, decision);

        if (merged is null)
        {
            if (waiting is not null)
                Items.Remove(waiting);
        }
        else if (waiting is null)
        {
            Items.Add(new Item { Id = Guid.NewGuid(), SubjectId = subjectId, Kind = merged.Value, RecordedAt = recordedAt });
        }
        else if (waiting.Kind != merged.Value)
        {
            waiting.Kind = merged.Value;
            waiting.RecordedAt = recordedAt;
        }

        return Task.CompletedTask;
    }

    public Task<int> ExpireAsync(DateTimeOffset recordedBefore, DateTimeOffset processedAt, CancellationToken cancellationToken = default)
    {
        List<Item> expired = [.. Waiting.Where(item => item.RecordedAt < recordedBefore)];
        foreach (Item item in expired)
            (item.ProcessedAt, item.Outcome) = (processedAt, OwnerNoticeOutcome.Expired);

        return Task.FromResult(expired.Count);
    }

    public Task<IReadOnlyList<OwnerNotice>> ListWaitingAsync(int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<OwnerNotice>>(
            [.. Waiting.OrderBy(item => item.RecordedAt).ThenBy(item => item.Id).Take(take)
                .Select(item => new OwnerNotice(item.Id, item.SubjectId, item.Kind, item.RecordedAt))]);

    public Task<bool> TryCompleteAsync(OwnerNotice notice, OwnerNoticeOutcome outcome, DateTimeOffset processedAt, CancellationToken cancellationToken = default)
    {
        BeforeComplete?.Invoke(notice);
        Item? item = Waiting.SingleOrDefault(candidate => candidate.Id == notice.Id && candidate.Kind == notice.Kind);
        if (item is null)
            return Task.FromResult(false);

        (item.ProcessedAt, item.Outcome) = (processedAt, outcome);
        return Task.FromResult(true);
    }

    public Task SetOutcomeAsync(Guid noticeId, OwnerNoticeOutcome outcome, CancellationToken cancellationToken = default)
    {
        Item? item = Items.SingleOrDefault(candidate => candidate.Id == noticeId && candidate.ProcessedAt is not null);
        if (item is not null)
            item.Outcome = outcome;

        return Task.CompletedTask;
    }

    public Task ReturnAsync(Guid noticeId, CancellationToken cancellationToken = default)
    {
        Item item = Items.Single(candidate => candidate.Id == noticeId);
        if (Waiting.Any(candidate => candidate.SubjectId == item.SubjectId))
            item.Outcome = OwnerNoticeOutcome.Outdated;
        else
            (item.ProcessedAt, item.Outcome) = (null, null);

        return Task.CompletedTask;
    }

    internal sealed class Item
    {
        public Guid Id { get; init; }

        public Guid SubjectId { get; init; }

        public OwnerNoticeKind Kind { get; set; }

        public DateTimeOffset RecordedAt { get; set; }

        public DateTimeOffset? ProcessedAt { get; set; }

        public OwnerNoticeOutcome? Outcome { get; set; }
    }
}
