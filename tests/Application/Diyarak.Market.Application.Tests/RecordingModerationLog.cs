using Diyarak.Market.Application.Moderation;

namespace Diyarak.Market.Application.Tests;

internal sealed class RecordingModerationLog : IModerationLog
{
    public List<ModerationLogEntry> Entries { get; } = [];

    public Task AppendAsync(ModerationLogEntry entry, CancellationToken cancellationToken = default)
    {
        Entries.Add(entry);
        return Task.CompletedTask;
    }

    public Task<ModerationLogPage> ListAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ModerationLogPage(
            [.. Entries.AsEnumerable().Reverse().Skip(skip).Take(take).Select(entry => new ModerationLogItem(entry, null))],
            Entries.Count > skip + take));

    public Task<IReadOnlyList<ModerationLogItem>> ListForSubjectAsync(
        ModerationLogSubject subjectType,
        Guid subjectId,
        int take,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ModerationLogItem>>(
            [.. Entries.AsEnumerable().Reverse()
                .Where(entry => entry.SubjectType == subjectType && entry.SubjectId == subjectId)
                .Take(take)
                .Select(entry => new ModerationLogItem(entry, null))]);
}
