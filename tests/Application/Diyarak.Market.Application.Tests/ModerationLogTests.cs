using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ModerationLogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Entries_trim_blank_notes_and_cap_long_text()
    {
        ModerationLogEntry blank = ModerationLogEntries.Create(Now, Guid.NewGuid(), ModerationLogAction.AgencyVerified, ModerationLogSubject.Agency, Guid.NewGuid(), "   ");
        ModerationLogEntry trimmed = ModerationLogEntries.Create(Now, Guid.NewGuid(), ModerationLogAction.AgencyRejected, ModerationLogSubject.Agency, Guid.NewGuid(), "  سجل ناقص  ");
        ModerationLogEntry capped = ModerationLogEntries.Create(
            Now, Guid.NewGuid(), ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, Guid.NewGuid(),
            new string('n', ModerationLogEntry.MaximumNoteLength + 10),
            new string('d', ModerationLogEntry.MaximumDetailsLength + 10));

        Assert.Null(blank.Note);
        Assert.Equal("سجل ناقص", trimmed.Note);
        Assert.Equal(ModerationLogEntry.MaximumNoteLength, capped.Note!.Length);
        Assert.Equal(ModerationLogEntry.MaximumDetailsLength, capped.Details!.Length);
        Assert.NotEqual(blank.Id, trimmed.Id);
    }

    [Fact]
    public async Task List_pages_newest_first()
    {
        var log = new RecordingModerationLog();
        for (int i = 0; i < ListModerationLogUseCase.PageSize + 1; i++)
            await log.AppendAsync(ModerationLogEntries.Create(Now.AddMinutes(i), Guid.NewGuid(), ModerationLogAction.AgencyVerified, ModerationLogSubject.Agency, Guid.NewGuid()));

        Result<ModerationLogPage> first = await new ListModerationLogUseCase(log).ExecuteAsync(1);
        Result<ModerationLogPage> second = await new ListModerationLogUseCase(log).ExecuteAsync(2);

        Assert.Equal(ListModerationLogUseCase.PageSize, first.Value.Items.Count);
        Assert.True(first.Value.HasMore);
        Assert.Equal(Now.AddMinutes(ListModerationLogUseCase.PageSize), first.Value.Items[0].Entry.OccurredAt);
        Assert.Equal(Now, Assert.Single(second.Value.Items).Entry.OccurredAt);
        Assert.False(second.Value.HasMore);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(ListModerationLogUseCase.MaximumPage + 1)]
    public async Task Pages_out_of_range_are_rejected(int page)
    {
        Result<ModerationLogPage> result = await new ListModerationLogUseCase(new RecordingModerationLog()).ExecuteAsync(page);

        Assert.Equal("moderation.log.invalid_request", result.Error.Code);
    }
}
