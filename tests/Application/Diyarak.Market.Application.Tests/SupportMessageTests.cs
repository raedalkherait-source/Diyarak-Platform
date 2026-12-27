using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.SupportMessages;
using Diyarak.Platform.BuildingBlocks;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class SupportMessageTests
{
    private readonly Messages _messages = new();

    [Fact]
    public async Task A_message_is_kept_trimmed_and_once()
    {
        var send = new SendSupportMessageUseCase(_messages, TimeProvider.System);

        Assert.True((await send.ExecuteAsync(SupportTopic.Complaint, " سامر ", " a@example.com ", " نص\n ")).IsSuccess);
        Assert.True((await send.ExecuteAsync(SupportTopic.Complaint, "سامر", "a@example.com", "نص")).IsSuccess);

        SupportMessage kept = Assert.Single(_messages.Items);
        Assert.Equal((SupportTopic.Complaint, "سامر", "a@example.com", "نص"), (kept.Topic, kept.Name, kept.Contact, kept.Text));
    }

    public static TheoryData<int, string?, string?, string?> Refused => new()
    {
        { 0, "س", "c", "t" }, { 6, "س", "c", "t" },
        { 1, null, "c", "t" }, { 1, " ", "c", "t" }, { 1, new string('n', 101), "c", "t" }, { 1, "n\0", "c", "t" },
        { 1, "س", "", "t" }, { 1, "س", new string('c', 101), "t" },
        { 1, "س", "c", " " }, { 1, "س", "c", new string('t', 2001) }, { 1, "س", "c", "t\0" },
    };

    [Theory]
    [MemberData(nameof(Refused))]
    public async Task An_incomplete_or_too_long_message_is_refused(int topic, string? name, string? contact, string? text)
    {
        Result result = await new SendSupportMessageUseCase(_messages, TimeProvider.System).ExecuteAsync((SupportTopic)topic, name, contact, text);

        Assert.Equal(SupportMessageErrors.InvalidRequest, result.Error);
        Assert.Empty(_messages.Items);
    }

    [Fact]
    public async Task All_senders_together_leave_only_so_many_in_an_hour()
    {
        var send = new SendSupportMessageUseCase(_messages, TimeProvider.System);
        for (int i = 0; i < SendSupportMessageUseCase.MaximumPerHour; i++)
            Assert.True((await send.ExecuteAsync(SupportTopic.Inquiry, "س", "c", $"{i}")).IsSuccess);

        Assert.Equal(SupportMessageErrors.TooManyMessages, (await send.ExecuteAsync(SupportTopic.Inquiry, "س", "c", "new")).Error);
    }

    [Fact]
    public async Task Closing_deletes_the_message_and_logs_nothing_of_it()
    {
        await new SendSupportMessageUseCase(_messages, TimeProvider.System).ExecuteAsync(SupportTopic.Support, "سامر", "a@example.com", "نص");
        Guid id = _messages.Items[0].Id, moderator = Guid.NewGuid();
        var log = new RecordingModerationLog();
        var close = new CloseSupportMessageUseCase(_messages, new StubMarketTransactionRunner(), log, TimeProvider.System);

        Assert.True((await close.ExecuteAsync(id, moderator)).IsSuccess);
        Assert.Equal(SupportMessageErrors.NotFound, (await close.ExecuteAsync(id, moderator)).Error);

        Assert.Empty(_messages.Items);
        ModerationLogEntry entry = Assert.Single(log.Entries);
        Assert.Equal((ModerationLogAction.SupportMessageClosed, ModerationLogSubject.SupportMessage, id, null, null), (entry.Action, entry.SubjectType, entry.SubjectId, entry.Note, entry.Details));
    }

    private sealed class Messages : ISupportMessageStore
    {
        public List<SupportMessage> Items { get; } = [];

        public Task AddAsync(SupportMessage message, CancellationToken cancellationToken = default)
        {
            Items.Add(message);
            return Task.CompletedTask;
        }

        public Task<bool> ExistsAsync(string contact, string text, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Exists(item => item.Contact == contact && item.Text == text));

        public Task<int> CountSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) => Task.FromResult(Items.Count(item => item.CreatedAt >= since));

        public Task<SupportMessagePage> ListAsync(int skip, int take, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Items.RemoveAll(item => item.Id == id) > 0);
    }
}
