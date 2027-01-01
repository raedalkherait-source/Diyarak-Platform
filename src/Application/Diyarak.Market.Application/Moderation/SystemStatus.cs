namespace Diyarak.Market.Application.Moderation;

/// <summary>What the backup script recorded about its newest good backup of one kind (ADR-0119).</summary>
/// <param name="SucceededAt">When that backup was taken.</param>
/// <param name="DueAt">When the next backup should have succeeded at the latest.</param>
public sealed record BackupState(DateTimeOffset SucceededAt, DateTimeOffset DueAt);

/// <param name="Database">The dumps on the server.</param>
/// <param name="Photos">The photos on the server.</param>
/// <param name="Outside">The copies outside the server, or <c>null</c> when the owner has not set them up (ADR-0271).</param>
/// <param name="Update">The last update of the platform and when the next one is due, or <c>null</c> until a start records one (ADR-0304).</param>
/// <param name="Monitor">The last time the monitor outside the server asked, or <c>null</c> until it has (ADR-0305).</param>
/// <param name="Verified">The last time a dump was restored to try it, or <c>null</c> until the script says something about it (ADR-0308).</param>
public sealed record BackupStates(
    BackupState? Database,
    BackupState? Photos,
    BackupState? Outside = null,
    BackupState? Update = null,
    BackupState? Monitor = null,
    BackupState? Verified = null);

/// <summary>Sign-in codes of the last day, which is as long as they are kept (ADR-0097).</summary>
/// <param name="FailedEmails">Emails whose code no email provider took, since the last code one did take.</param>
/// <param name="UnusedEmails">Emails that were sent a code nobody used, since the last code somebody used.</param>
/// <param name="UnusedNewAddressCodes">Codes of the day sent to emails without an account that nobody used (ADR-0123).</param>
/// <param name="RefusedEmails">Emails that the mail server refused, since the last code it did take.</param>
public sealed record SignInCodeState(int FailedEmails, int UnusedEmails, int UnusedNewAddressCodes, int RefusedEmails = 0);

/// <param name="UnusedNewAddressCodes">So many in a day suggest that somebody spends the email credit on purpose.</param>
/// <param name="UnusedNewAddressCodesPerHour">So many in an hour, and new addresses get no codes until it has passed (ADR-0296).</param>
public sealed record SystemStatusLimits(int UnusedNewAddressCodes, int UnusedNewAddressCodesPerHour);

public sealed record StorageSpace(long FreeBytes, long TotalBytes);

public interface ISystemStatusStore
{
    public Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default);

    /// <summary>Photo files that were queued for deletion before <paramref name="queuedBefore"/> and are still there.</summary>
    public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Unused codes of new addresses count from <paramref name="since"/>. A code newer than <paramref name="sentBefore"/> may still be on its way to the mail server, and
    /// one newer than <paramref name="usableBefore"/> may still be used.
    /// </summary>
    public Task<SignInCodeState> GetSignInCodesAsync(DateTimeOffset since, DateTimeOffset sentBefore, DateTimeOffset usableBefore, CancellationToken cancellationToken = default);

    /// <summary>Codes sent to emails without an account that nobody used yet, as the sign-in itself counts them.</summary>
    public Task<int> CountUnusedNewAddressCodesAsync(DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Keeps only the newest visit of the monitor outside the server (ADR-0305).</summary>
    public Task RecordSiteMonitorVisitAsync(DateTimeOffset at, DateTimeOffset dueAt, CancellationToken cancellationToken = default);
}

/// <summary>Space on the disk that holds the photos; on a single server also the database and backups.</summary>
public interface IStorageSpaceReader
{
    /// <returns><c>null</c> when the space cannot be read.</returns>
    public StorageSpace? Read();
}

/// <param name="Sent">Messages of the last 24 hours.</param>
/// <param name="DailyLimit">What the mailbox may send in 24 hours, or 0 when nobody has said.</param>
/// <param name="SentLastHour">Messages of the last hour.</param>
/// <param name="HourlyLimit">What the mailbox may send in an hour, or 0 when nobody has said.</param>
/// <param name="NoticesWait">Only sign-in codes still go out.</param>
public sealed record MailAllowanceState(int Sent, int DailyLimit, int SentLastHour, int HourlyLimit, bool NoticesWait);

/// <summary>Background work whose last runs failed, since this server started (ADR-0306).</summary>
/// <param name="Name">Which work, as the API names it.</param>
/// <param name="Failures">Runs in a row that failed.</param>
/// <param name="Since">When the first of them failed.</param>
public sealed record FailingWork(string Name, int Failures, DateTimeOffset Since);

/// <summary>The background work of this server (ADR-0306).</summary>
public interface IBackgroundWorkState
{
    /// <summary>The work whose last run failed.</summary>
    public IReadOnlyList<FailingWork> Read();
}

/// <summary>What the mailbox may still send (ADR-0293). Not there without a mail server.</summary>
public interface IMailAllowance
{
    public MailAllowanceState Read();
}

/// <summary>Problems somebody has to fix on the server.</summary>
public enum SystemProblem
{
    DatabaseBackupMissing = 1,
    DatabaseBackupLate = 2,
    PhotoBackupMissing = 3,
    PhotoBackupLate = 4,
    DiskAlmostFull = 5,
    PhotoFilesStuck = 6,
    SignInCodesFailing = 7,
    SignInCodesUnused = 8,
    SignInCodesWasted = 9,
    OutsideCopyMissing = 10,
    OutsideCopyLate = 11,
    MailAllowanceLow = 12,
    NewAddressesPaused = 13,
    UpdateLate = 14,
    SiteMonitorStopped = 15,
    BackgroundWorkFailing = 16,
    BackupUntested = 17,
}

public sealed record SystemStatus(
    IReadOnlyList<SystemProblem> Problems,
    DateTimeOffset? DatabaseBackupAt,
    DateTimeOffset? PhotoBackupAt,
    StorageSpace? Space,
    int StuckPhotoFiles,
    SignInCodeState SignInCodes,
    DateTimeOffset? OutsideCopyAt = null,
    MailAllowanceState? Mail = null,
    int UnusedNewAddressCodesLastHour = 0,
    DateTimeOffset? UpdatedAt = null,
    DateTimeOffset? MonitoredAt = null,
    IReadOnlyList<FailingWork>? FailingWork = null,
    DateTimeOffset? BackupTestedAt = null);

/// <summary>Collects what otherwise only the server's logs show, for the review panel.</summary>
public sealed class GetSystemStatusUseCase(
    ISystemStatusStore store,
    IStorageSpaceReader space,
    TimeProvider timeProvider,
    SystemStatusLimits limits,
    IMailAllowance? mail = null,
    IBackgroundWorkState? work = null)
{
    /// <summary>The disk is almost full below this share of free space, or below <see cref="MinimumFreeBytes"/>.</summary>
    public const double MinimumFreeShare = 0.1;

    public const long MinimumFreeBytes = 3L * 1024 * 1024 * 1024;

    /// <summary>A queued photo file has been tried at least twice by then (ADR-0116).</summary>
    public static readonly TimeSpan StuckAfter = TimeSpan.FromHours(4);

    /// <summary>One email can fail for its own reasons, such as a mailbox that is full.</summary>
    public const int MinimumFailedEmails = 2;

    /// <summary>People do mistype their email. This many in a row, and the server probably refuses every address (ADR-0302).</summary>
    public const int MinimumRefusedEmails = 5;

    /// <summary>
    /// People do give up on a code. This many in a row who all do suggests that messages the mail server
    /// takes do not arrive.
    /// </summary>
    public const int MinimumUnusedEmails = 5;

    /// <summary>A run fails while the database restarts, as it does in an update. This many in a row, and something is broken (ADR-0306).</summary>
    public const int MinimumWorkFailures = 3;

    /// <summary>Longer than the mail server's timeout.</summary>
    public static readonly TimeSpan SendingTime = TimeSpan.FromMinutes(1);

    /// <summary>Longer than a code can be used.</summary>
    public static readonly TimeSpan UnusedAfter = TimeSpan.FromMinutes(20);

    internal static async Task<SignInCodeState> ReadCodesAsync(ISystemStatusStore store, DateTimeOffset now, CancellationToken cancellationToken)
    {
        SignInCodeState codes = await store.GetSignInCodesAsync(now.AddDays(-1), now - SendingTime, now - UnusedAfter, cancellationToken);
        return codes.RefusedEmails >= MinimumRefusedEmails ? codes with { FailedEmails = codes.FailedEmails + codes.RefusedEmails } : codes;
    }

    internal static bool Fail(SignInCodeState codes) => codes.FailedEmails >= MinimumFailedEmails;

    public async Task<SystemStatus> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        BackupStates backups = await store.GetBackupsAsync(cancellationToken);
        int stuck = await store.CountPhotoFileDeletionsAsync(now - StuckAfter, cancellationToken);
        StorageSpace? disk = space.Read();

        SignInCodeState codes = await ReadCodesAsync(store, now, cancellationToken);

        int lastHour = await store.CountUnusedNewAddressCodesAsync(now.AddHours(-1), cancellationToken);
        MailAllowanceState? allowance = mail?.Read();
        IReadOnlyList<FailingWork> failing = work is null ? [] : [.. work.Read().Where(failed => failed.Failures >= MinimumWorkFailures)];

        List<SystemProblem> problems = [];
        if (Fail(codes))
            problems.Add(SystemProblem.SignInCodesFailing);
        if (codes.UnusedEmails >= MinimumUnusedEmails)
            problems.Add(SystemProblem.SignInCodesUnused);
        if (codes.UnusedNewAddressCodes >= limits.UnusedNewAddressCodes)
            problems.Add(SystemProblem.SignInCodesWasted);
        if (lastHour >= limits.UnusedNewAddressCodesPerHour)
            problems.Add(SystemProblem.NewAddressesPaused);
        if (allowance is { NoticesWait: true })
            problems.Add(SystemProblem.MailAllowanceLow);
        AddBackupProblem(backups.Database, SystemProblem.DatabaseBackupMissing, SystemProblem.DatabaseBackupLate);
        AddBackupProblem(backups.Photos, SystemProblem.PhotoBackupMissing, SystemProblem.PhotoBackupLate);
        DateTimeOffset? outsideAt = Happened(backups.Outside);
        if (now > backups.Outside?.DueAt)
            problems.Add(outsideAt is null ? SystemProblem.OutsideCopyMissing : SystemProblem.OutsideCopyLate);
        if (now > backups.Verified?.DueAt)
            problems.Add(SystemProblem.BackupUntested);
        if (now > backups.Update?.DueAt)
            problems.Add(SystemProblem.UpdateLate);
        if (now > backups.Monitor?.DueAt)
            problems.Add(SystemProblem.SiteMonitorStopped);
        if (failing.Count > 0)
            problems.Add(SystemProblem.BackgroundWorkFailing);
        if (disk is not null && (disk.FreeBytes < MinimumFreeBytes || disk.FreeBytes < disk.TotalBytes * MinimumFreeShare))
            problems.Add(SystemProblem.DiskAlmostFull);
        if (stuck > 0)
            problems.Add(SystemProblem.PhotoFilesStuck);

        return new SystemStatus(problems, backups.Database?.SucceededAt, backups.Photos?.SucceededAt, disk, stuck, codes, outsideAt, allowance, lastHour, backups.Update?.SucceededAt, backups.Monitor?.SucceededAt, failing, Happened(backups.Verified));

        // The script records the epoch until the first time.
        static DateTimeOffset? Happened(BackupState? state) => state is not null && state.SucceededAt > DateTimeOffset.UnixEpoch ? state.SucceededAt : null;

        void AddBackupProblem(BackupState? state, SystemProblem missing, SystemProblem late)
        {
            if (state is null)
                problems.Add(missing);
            else if (now > state.DueAt)
                problems.Add(late);
        }
    }
}

/// <summary>The monitor outside the server has asked (ADR-0305).</summary>
public sealed class RecordSiteMonitorVisitUseCase(ISystemStatusStore store, TimeProvider timeProvider)
{
    /// <summary>The monitor asks every quarter of an hour, and GitHub starts some of its runs late or drops them.</summary>
    public static readonly TimeSpan SilentAfter = TimeSpan.FromHours(6);

    public Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        return store.RecordSiteMonitorVisitAsync(now, now + SilentAfter, cancellationToken);
    }
}

/// <summary>Whether codes go out, by the same rule as in the review panel, which nobody can open when they do not (ADR-0303).</summary>
public sealed class CheckSignInCodesUseCase(ISystemStatusStore store, TimeProvider timeProvider)
{
    public async Task<bool> ExecuteAsync(CancellationToken cancellationToken = default) =>
        !GetSystemStatusUseCase.Fail(await GetSystemStatusUseCase.ReadCodesAsync(store, timeProvider.GetUtcNow(), cancellationToken));
}
