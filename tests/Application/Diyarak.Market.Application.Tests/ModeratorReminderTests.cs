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
        new RemindModeratorsUseCase(
            _fakes,
            new GetSystemStatusUseCase(_fakes, _fakes, _time, new SystemStatusLimits(50, 25), _fakes),
            _fakes,
            _fakes,
            _fakes,
            _fakes,
            _time).ExecuteAsync();

    [Fact]
    public async Task Nothing_is_sent_and_the_day_stays_open_while_nothing_waits()
    {
        Assert.Null(await RunAsync());
        Assert.Null(_fakes.Day);

        _fakes.Waiting = 3;
        Assert.Equal(new ModeratorReminderRun(3, 0, 2, 0), await RunAsync());
    }

    [Fact]
    public async Task Each_moderator_is_told_once_a_day_and_again_the_next_day()
    {
        _fakes.Waiting = 1;

        Assert.NotNull(await RunAsync());
        Assert.Null(await RunAsync());
        // Added from the panel with the number of an administrator, and one whose account is gone.
        Assert.Equal(["u963911000111@example.test", "u963933000333@example.test"], _fakes.Sent);

        // 21:30 UTC is after midnight in Damascus.
        _time.SetUtcNow(new DateTimeOffset(2026, 12, 27, 21, 30, 0, TimeSpan.Zero));
        Assert.NotNull(await RunAsync());
        Assert.Equal(4, _fakes.Sent.Count);
    }

    [Fact]
    public async Task One_failure_does_not_keep_the_message_from_the_others()
    {
        _fakes.Waiting = 1;
        _fakes.Unreachable = "u963911000111@example.test";

        Assert.Equal(new ModeratorReminderRun(1, 0, 1, 1), await RunAsync());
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

    [Fact]
    public async Task Problems_of_the_server_go_to_those_who_have_it()
    {
        _fakes.BackupLate = true;

        Assert.Equal(new ModeratorReminderRun(0, 1, 1, 0), await RunAsync());
        Assert.Equal(["u963911000111@example.test"], _fakes.Sent);
        Assert.Equal([SystemProblem.DatabaseBackupLate], _fakes.Problems["u963911000111@example.test"]);
        // Once a day, as the rest.
        Assert.Null(await RunAsync());
    }

    [Fact]
    public async Task Waiting_work_goes_to_all_and_problems_only_to_those_who_have_the_server()
    {
        _fakes.BackupLate = true;
        _fakes.Waiting = 2;

        Assert.Equal(new ModeratorReminderRun(2, 1, 2, 0), await RunAsync());
        Assert.Equal([SystemProblem.DatabaseBackupLate], _fakes.Problems["u963911000111@example.test"]);
        Assert.Empty(_fakes.Problems["u963933000333@example.test"]);
    }

    [Fact]
    public async Task Problems_that_pass_by_themselves_send_nothing()
    {
        _fakes.MailLow = true;
        _fakes.UnusedCodesLastHour = 25;

        Assert.Null(await RunAsync());
        Assert.Null(_fakes.Day);
    }

    private sealed class Fakes : ISystemStatusStore, IStorageSpaceReader, IMailAllowance, IWaitingWorkQuery, IModeratorReminderStore, IModeratorRepository, IConfiguredModerators, IModeratorReminderSender
    {
        public int Waiting { get; set; }
        public DateOnly? Day { get; private set; }
        public bool TakenByAnother { get; set; }
        public string? Unreachable { get; set; }
        public List<string> Sent { get; } = [];
        public Dictionary<string, IReadOnlyList<SystemProblem>> Problems { get; } = [];
        public bool BackupLate { get; set; }
        public bool MailLow { get; set; }
        public int UnusedCodesLastHour { get; set; }

        public IReadOnlyList<string> Emails => ["u963911000111@example.test"];
        public bool Contains(EmailAddress email) => Emails.Contains(email.Value);

        public Task<int> CountAsync(CancellationToken cancellationToken = default) => Task.FromResult(Waiting);
        public Task<bool> WasRemindedAsync(DateOnly day, CancellationToken cancellationToken = default) => Task.FromResult(Day == day);

        public Task<bool> TryClaimAsync(DateOnly day, CancellationToken cancellationToken = default)
        {
            Day = day;
            return Task.FromResult(!TakenByAnother);
        }

        public Task<bool> SendAsync(EmailAddress email, int waiting, IReadOnlyList<SystemProblem> problems, CancellationToken cancellationToken = default)
        {
            if (email.Value == Unreachable)
                return Task.FromResult(false);
            Sent.Add(email.Value);
            Problems[email.Value] = problems;
            return Task.FromResult(true);
        }

        public Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default)
        {
            BackupState good = new(DateTimeOffset.UnixEpoch, DateTimeOffset.MaxValue);
            return Task.FromResult(new BackupStates(BackupLate ? good with { DueAt = DateTimeOffset.UnixEpoch } : good, good));
        }

        public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default) => Task.FromResult(0);

        public Task<SignInCodeState> GetSignInCodesAsync(DateTimeOffset since, DateTimeOffset sentBefore, DateTimeOffset usableBefore, CancellationToken cancellationToken = default) =>
            Task.FromResult(new SignInCodeState(0, 0, 0));

        public Task<int> CountUnusedNewAddressCodesAsync(DateTimeOffset since, CancellationToken cancellationToken = default) => Task.FromResult(UnusedCodesLastHour);
        public Task RecordSiteMonitorVisitAsync(DateTimeOffset at, DateTimeOffset dueAt, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        StorageSpace? IStorageSpaceReader.Read() => null;
        MailAllowanceState IMailAllowance.Read() => new(700, 1000, 0, 0, MailLow);

        public Task<IReadOnlyList<ModeratorItem>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ModeratorItem>>([Item("u963933000333@example.test"), Item("u963911000111@example.test"), Item(null)]);

        private static ModeratorItem Item(string? email) => new(new Moderator(Guid.NewGuid(), DateTimeOffset.UnixEpoch, Guid.NewGuid()), email);

        public Task<bool> IsModeratorAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> TryAddAsync(Moderator moderator, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
