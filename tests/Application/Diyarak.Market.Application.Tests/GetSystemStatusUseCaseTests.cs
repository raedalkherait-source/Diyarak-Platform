using Diyarak.Market.Application.Moderation;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class GetSystemStatusUseCaseTests
{
    private const long Gigabyte = 1024L * 1024 * 1024;
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly BackupState Current = new(Now.AddHours(-26), Now);
    private static readonly BackupState Late = new(Now.AddHours(-27), Now.AddTicks(-1));

    [Theory]
    [InlineData(24, false)]
    [InlineData(25, true)]
    public async Task It_says_when_new_visitors_get_no_codes_now(int lastHour, bool paused)
    {
        SystemStatus status = await new GetSystemStatusUseCase(
            new Store(new BackupStates(null, null), 0, new SignInCodeState(0, 0, 0)) { LastHour = lastHour }, new Space(null), new FakeTimeProvider(Now), new SystemStatusLimits(50, 25)).ExecuteAsync();

        Assert.Equal((paused, lastHour), (status.Problems.Contains(SystemProblem.NewAddressesPaused), status.UnusedNewAddressCodesLastHour));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task It_says_when_only_codes_still_go_out(bool wait)
    {
        var state = new MailAllowanceState(350, 500, 20, 50, wait);
        SystemStatus status = await new GetSystemStatusUseCase(
            new Store(new BackupStates(null, null), 0, new SignInCodeState(0, 0, 0)), new Space(null), new FakeTimeProvider(Now), new SystemStatusLimits(50, 25), new Allowance(state)).ExecuteAsync();

        Assert.Equal((wait, state), (status.Problems.Contains(SystemProblem.MailAllowanceLow), status.Mail));
    }

    private sealed class Allowance(MailAllowanceState state) : IMailAllowance
    {
        public MailAllowanceState Read() => state;
    }

    [Fact]
    public async Task All_is_well_with_current_backups_and_space()
    {
        SystemStatus status = await RunAsync(new BackupStates(Current, Current), new StorageSpace(40 * Gigabyte, 80 * Gigabyte));

        Assert.Empty(status.Problems);
        Assert.Equal((Current.SucceededAt, Current.SucceededAt), (status.DatabaseBackupAt, status.PhotoBackupAt));
        Assert.Equal(new StorageSpace(40 * Gigabyte, 80 * Gigabyte), status.Space);
    }

    [Fact]
    public async Task Late_and_missing_backups_are_problems()
    {
        Assert.Equal([SystemProblem.DatabaseBackupLate, SystemProblem.PhotoBackupLate], (await RunAsync(new BackupStates(Late, Late), null)).Problems);
        Assert.Equal([SystemProblem.DatabaseBackupMissing, SystemProblem.PhotoBackupMissing], (await RunAsync(new BackupStates(null, null), null)).Problems);
    }

    [Fact]
    public async Task A_platform_that_was_not_updated_for_long_is_a_problem()
    {
        var updated = new BackupState(Now.AddDays(-39), Now);
        SystemStatus current = await RunAsync(new BackupStates(Current, Current, Update: updated), null);
        Assert.Empty(current.Problems);
        Assert.Equal(updated.SucceededAt, current.UpdatedAt);

        Assert.Equal([SystemProblem.UpdateLate], (await RunAsync(new BackupStates(Current, Current, Update: updated with { DueAt = Now.AddTicks(-1) }), null)).Problems);

        // Until a start has recorded one, nothing is known.
        SystemStatus unknown = await RunAsync(new BackupStates(Current, Current), null);
        Assert.Empty(unknown.Problems);
        Assert.Null(unknown.UpdatedAt);
    }

    [Fact]
    public async Task A_backup_that_was_not_restored_to_try_it_for_long_is_a_problem()
    {
        var tried = new BackupState(Now.AddDays(-9), Now);
        SystemStatus current = await RunAsync(new BackupStates(Current, Current, Verified: tried), null);
        Assert.Empty(current.Problems);
        Assert.Equal(tried.SucceededAt, current.BackupTestedAt);

        Assert.Equal([SystemProblem.BackupUntested], (await RunAsync(new BackupStates(Current, Current, Verified: tried with { DueAt = Now.AddTicks(-1) }), null)).Problems);

        // The script records the epoch until the first time.
        SystemStatus never = await RunAsync(new BackupStates(Current, Current, Verified: new BackupState(DateTimeOffset.UnixEpoch, Now.AddTicks(-1))), null);
        Assert.Equal([SystemProblem.BackupUntested], never.Problems);
        Assert.Null(never.BackupTestedAt);
    }

    [Fact]
    public async Task A_monitor_that_stopped_asking_is_a_problem_once_it_has_asked()
    {
        var asked = new BackupState(Now.AddHours(-5), Now.AddHours(1));
        SystemStatus current = await RunAsync(new BackupStates(Current, Current, Monitor: asked), null);
        Assert.Empty(current.Problems);
        Assert.Equal(asked.SucceededAt, current.MonitoredAt);

        Assert.Equal([SystemProblem.SiteMonitorStopped], (await RunAsync(new BackupStates(Current, Current, Monitor: asked with { DueAt = Now.AddTicks(-1) }), null)).Problems);

        // The owner may not have set it up, or may use another one.
        SystemStatus never = await RunAsync(new BackupStates(Current, Current), null);
        Assert.Empty(never.Problems);
        Assert.Null(never.MonitoredAt);
    }

    [Fact]
    public async Task Background_work_that_failed_three_times_in_a_row_is_a_problem()
    {
        FailingWork twice = new("OwnerNotices", 2, Now.AddMinutes(-30)), thrice = new("SavedSearchAlerts", 3, Now.AddHours(-2));
        var store = new Store(new BackupStates(Current, Current), 0, new SignInCodeState(0, 0, 0));
        SystemStatus status = await new GetSystemStatusUseCase(store, new Space(null), new FakeTimeProvider(Now), new SystemStatusLimits(50, 25), work: new Work([twice, thrice])).ExecuteAsync();
        Assert.Equal([SystemProblem.BackgroundWorkFailing], status.Problems);
        Assert.Equal([thrice], status.FailingWork);

        // A run fails while the database restarts, as it does in an update.
        SystemStatus restart = await new GetSystemStatusUseCase(store, new Space(null), new FakeTimeProvider(Now), new SystemStatusLimits(50, 25), work: new Work([twice])).ExecuteAsync();
        Assert.Empty(restart.Problems);
        Assert.Empty(restart.FailingWork!);
    }

    [Fact]
    public async Task A_visit_of_the_monitor_is_due_again_within_hours()
    {
        var store = new Store(new BackupStates(Current, Current), 0, new SignInCodeState(0, 0, 0));
        await new RecordSiteMonitorVisitUseCase(store, new FakeTimeProvider(Now)).ExecuteAsync();
        Assert.Equal([new BackupState(Now, Now.AddHours(6))], store.Visits);
    }

    [Fact]
    public async Task Copies_outside_the_server_are_a_problem_only_when_they_were_set_up()
    {
        Assert.Null((await RunAsync(new BackupStates(Current, Current), null)).OutsideCopyAt);
        Assert.Equal(Current.SucceededAt, (await RunAsync(new BackupStates(Current, Current, Current), null)).OutsideCopyAt);
        Assert.Equal([SystemProblem.OutsideCopyLate], (await RunAsync(new BackupStates(Current, Current, Late), null)).Problems);

        // The script records the epoch until the first copy has arrived.
        var none = new BackupState(DateTimeOffset.UnixEpoch, Now);
        SystemStatus waiting = await RunAsync(new BackupStates(Current, Current, none), null);
        Assert.Empty(waiting.Problems);
        Assert.Null(waiting.OutsideCopyAt);
        Assert.Equal([SystemProblem.OutsideCopyMissing], (await RunAsync(new BackupStates(Current, Current, none with { DueAt = Now.AddTicks(-1) }), null)).Problems);
    }

    [Theory]
    [InlineData(4, 40, false)]
    [InlineData(39, 400, true)]
    [InlineData(2, 10, true)]
    [InlineData(3, 10, false)]
    public async Task Little_space_is_a_problem(int free, int total, bool problem)
    {
        SystemStatus status = await RunAsync(new BackupStates(Current, Current), new StorageSpace(free * Gigabyte, total * Gigabyte));

        Assert.Equal(problem, status.Problems.Contains(SystemProblem.DiskAlmostFull));
    }

    [Fact]
    public async Task Files_that_stayed_queued_are_a_problem()
    {
        SystemStatus status = await RunAsync(new BackupStates(Current, Current), null, stuck: 3);

        Assert.Equal([SystemProblem.PhotoFilesStuck], status.Problems);
        Assert.Equal(3, status.StuckPhotoFiles);
    }

    [Theory]
    [InlineData(1, 4, 49, false, false, false)]
    [InlineData(2, 0, 0, true, false, false)]
    [InlineData(0, 5, 0, false, true, false)]
    [InlineData(0, 0, 50, false, false, true)]
    public async Task Codes_that_fail_or_that_nobody_uses_are_a_problem(int failed, int unused, int newEmails, bool failing, bool ignored, bool wasted)
    {
        SystemStatus status = await RunAsync(new BackupStates(Current, Current), null, codes: new SignInCodeState(failed, unused, newEmails));

        Assert.Equal(failing, status.Problems.Contains(SystemProblem.SignInCodesFailing));
        Assert.Equal(ignored, status.Problems.Contains(SystemProblem.SignInCodesUnused));
        Assert.Equal(wasted, status.Problems.Contains(SystemProblem.SignInCodesWasted));
        Assert.Equal(new SignInCodeState(failed, unused, newEmails), status.SignInCodes);
    }

    [Theory]
    [InlineData(1, 4, false, 1)]
    [InlineData(0, 5, true, 5)]
    [InlineData(1, 5, true, 6)]
    public async Task A_server_that_refuses_every_address_is_a_problem_and_a_typing_mistake_is_not(int failed, int refused, bool problem, int shown)
    {
        var codes = new SignInCodeState(failed, 0, 0, refused);
        SystemStatus status = await RunAsync(new BackupStates(Current, Current), null, codes: codes);
        Assert.Equal(!problem, await new CheckSignInCodesUseCase(new Store(new BackupStates(null, null), 0, codes), new FakeTimeProvider(Now)).ExecuteAsync());

        Assert.Equal((problem, shown), (status.Problems.Contains(SystemProblem.SignInCodesFailing), status.SignInCodes.FailedEmails));
    }

    private static Task<SystemStatus> RunAsync(BackupStates backups, StorageSpace? space, int stuck = 0, SignInCodeState? codes = null) =>
        new GetSystemStatusUseCase(new Store(backups, stuck, codes ?? new SignInCodeState(0, 0, 0)), new Space(space), new FakeTimeProvider(Now), new SystemStatusLimits(50, 25)).ExecuteAsync();

    private sealed class Store(BackupStates backups, int stuck, SignInCodeState codes) : ISystemStatusStore
    {
        public Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default) => Task.FromResult(backups);

        public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default) =>
            Task.FromResult(queuedBefore == Now - GetSystemStatusUseCase.StuckAfter ? stuck : -1);

        public Task<int> CountUnusedNewAddressCodesAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(since == Now.AddHours(-1) ? LastHour : throw new ArgumentOutOfRangeException(nameof(since)));

        public int LastHour { get; init; }

        public List<BackupState> Visits { get; } = [];

        public Task RecordSiteMonitorVisitAsync(DateTimeOffset at, DateTimeOffset dueAt, CancellationToken cancellationToken = default)
        {
            Visits.Add(new BackupState(at, dueAt));
            return Task.CompletedTask;
        }

        public Task<SignInCodeState> GetSignInCodesAsync(DateTimeOffset since, DateTimeOffset sentBefore, DateTimeOffset usableBefore, CancellationToken cancellationToken = default) =>
            Task.FromResult((since, sentBefore, usableBefore) == (Now.AddDays(-1), Now.AddMinutes(-1), Now.AddMinutes(-20)) ? codes : new SignInCodeState(99, 99, 99));
    }

    private sealed class Work(IReadOnlyList<FailingWork> failing) : IBackgroundWorkState
    {
        public IReadOnlyList<FailingWork> Read() => failing;
    }

    private sealed class Space(StorageSpace? space) : IStorageSpaceReader
    {
        public StorageSpace? Read() => space;
    }
}
