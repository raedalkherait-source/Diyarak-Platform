using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class ModeratorReminderTests
{
    private readonly Fakes _fakes = new();
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 27, 8, 0, 0, TimeSpan.Zero));

    private Task<ModeratorReminderRun?> RunAsync() =>
        new RemindModeratorsUseCase(_fakes, _fakes, _fakes, _fakes, _fakes, _time).ExecuteAsync();

    [Fact]
    public async Task Nothing_is_sent_and_the_day_stays_open_while_nothing_waits()
    {
        Assert.Null(await RunAsync());
        Assert.Null(_fakes.Day);

        _fakes.Waiting = 3;
        Assert.Equal(new ModeratorReminderRun(3, 2, 0), await RunAsync());
    }

    [Fact]
    public async Task Each_moderator_is_told_once_a_day_and_again_the_next_day()
    {
        _fakes.Waiting = 1;

        Assert.NotNull(await RunAsync());
        Assert.Null(await RunAsync());
        // Added from the panel with the number of an administrator, and one whose account is gone.
        Assert.Equal(["+963911000111", "+963933000333"], _fakes.Sent);

        // 21:30 UTC is after midnight in Damascus.
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 27, 21, 30, 0, TimeSpan.Zero));
        Assert.NotNull(await RunAsync());
        Assert.Equal(4, _fakes.Sent.Count);
    }

    [Fact]
    public async Task One_failure_does_not_keep_the_message_from_the_others()
    {
        _fakes.Waiting = 1;
        _fakes.Unreachable = "+963911000111";

        Assert.Equal(new ModeratorReminderRun(1, 1, 1), await RunAsync());
        Assert.Null(await RunAsync());
    }

    [Fact]
    public async Task Another_instance_that_took_the_day_sends_alone()
    {
        _fakes.Waiting = 1;
        _fakes.TakenByAnother = true;

        Assert.Null(await RunAsync());
        Assert.Empty(_fakes.Sent);
    }

    private sealed class Fakes : IWaitingWorkQuery, IModeratorReminderStore, IModeratorRepository, IConfiguredModerators, IModeratorReminderSender
    {
        public int Waiting { get; set; }
        public DateOnly? Day { get; private set; }
        public bool TakenByAnother { get; set; }
        public string? Unreachable { get; set; }
        public List<string> Sent { get; } = [];

        public IReadOnlyList<string> PhoneNumbers => ["+963911000111"];
        public bool Contains(PhoneNumber phoneNumber) => throw new NotSupportedException();

        public Task<int> CountAsync(CancellationToken cancellationToken = default) => Task.FromResult(Waiting);
        public Task<bool> WasRemindedAsync(DateOnly day, CancellationToken cancellationToken = default) => Task.FromResult(Day == day);

        public Task<bool> TryClaimAsync(DateOnly day, CancellationToken cancellationToken = default)
        {
            Day = day;
            return Task.FromResult(!TakenByAnother);
        }

        public Task<bool> SendAsync(PhoneNumber phoneNumber, int waiting, CancellationToken cancellationToken = default)
        {
            if (phoneNumber.Value == Unreachable)
                return Task.FromResult(false);
            Sent.Add(phoneNumber.Value);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<ModeratorItem>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModeratorItem>>([Item("+963933000333"), Item("+963911000111"), Item(null)]);

        private static ModeratorItem Item(string? phone) => new(new Moderator(Guid.NewGuid(), DateTimeOffset.UnixEpoch, Guid.NewGuid()), phone);

        public Task<bool> IsModeratorAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> TryAddAsync(Moderator moderator, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
