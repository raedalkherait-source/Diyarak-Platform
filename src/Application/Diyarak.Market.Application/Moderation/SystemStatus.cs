namespace Diyarak.Market.Application.Moderation;

/// <summary>What the backup script recorded about its newest good backup of one kind (ADR-0119).</summary>
/// <param name="SucceededAt">When that backup was taken.</param>
/// <param name="DueAt">When the next backup should have succeeded at the latest.</param>
public sealed record BackupState(DateTimeOffset SucceededAt, DateTimeOffset DueAt);

/// <param name="Database">The dumps on the server.</param>
/// <param name="Photos">The photos on the server.</param>
/// <param name="Outside">The copies outside the server, or <c>null</c> when the owner has not set them up (ADR-0271).</param>
public sealed record BackupStates(BackupState? Database, BackupState? Photos, BackupState? Outside = null);

/// <summary>Sign-in codes of the last day, which is as long as they are kept (ADR-0097).</summary>
/// <param name="FailedPhones">Phones whose code no SMS provider took, since the last code one did take.</param>
/// <param name="UnusedPhones">Phones that were sent a code nobody used, since the last code somebody used.</param>
/// <param name="UnusedNewNumberCodes">Codes of the day sent to phones without an account that nobody used (ADR-0123).</param>
public sealed record SignInCodeState(int FailedPhones, int UnusedPhones, int UnusedNewNumberCodes);

/// <param name="UnusedNewNumberCodes">So many in a day suggest that somebody spends the SMS credit on purpose.</param>
public sealed record SystemStatusLimits(int UnusedNewNumberCodes);

public sealed record StorageSpace(long FreeBytes, long TotalBytes);

public interface ISystemStatusStore
{
    public Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default);

    /// <summary>Photo files that were queued for deletion before <paramref name="queuedBefore"/> and are still there.</summary>
    public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default);

    /// <summary>
    /// Unused codes of new numbers count from <paramref name="since"/>. A code newer than <paramref name="sentBefore"/> may still be on its way to the provider, and
    /// one newer than <paramref name="usableBefore"/> may still be used.
    /// </summary>
    public Task<SignInCodeState> GetSignInCodesAsync(DateTimeOffset since, DateTimeOffset sentBefore, DateTimeOffset usableBefore, CancellationToken cancellationToken = default);
}

/// <summary>Space on the disk that holds the photos; on a single server also the database and backups.</summary>
public interface IStorageSpaceReader
{
    /// <returns><c>null</c> when the space cannot be read.</returns>
    public StorageSpace? Read();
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
}

public sealed record SystemStatus(
    IReadOnlyList<SystemProblem> Problems,
    DateTimeOffset? DatabaseBackupAt,
    DateTimeOffset? PhotoBackupAt,
    StorageSpace? Space,
    int StuckPhotoFiles,
    SignInCodeState SignInCodes,
    DateTimeOffset? OutsideCopyAt = null);

/// <summary>Collects what otherwise only the server's logs show, for the review panel.</summary>
public sealed class GetSystemStatusUseCase(ISystemStatusStore store, IStorageSpaceReader space, TimeProvider timeProvider, SystemStatusLimits limits)
{
    /// <summary>The disk is almost full below this share of free space, or below <see cref="MinimumFreeBytes"/>.</summary>
    public const double MinimumFreeShare = 0.1;

    public const long MinimumFreeBytes = 3L * 1024 * 1024 * 1024;

    /// <summary>A queued photo file has been tried at least twice by then (ADR-0116).</summary>
    public static readonly TimeSpan StuckAfter = TimeSpan.FromHours(4);

    /// <summary>One phone can fail for its own reasons, such as a number the provider does not serve.</summary>
    public const int MinimumFailedPhones = 2;

    /// <summary>
    /// People do give up on a code. This many in a row who all do suggests that messages a provider
    /// accepts do not arrive.
    /// </summary>
    public const int MinimumUnusedPhones = 5;

    /// <summary>Longer than every provider's timeout together.</summary>
    public static readonly TimeSpan SendingTime = TimeSpan.FromMinutes(1);

    /// <summary>Longer than a code can be used.</summary>
    public static readonly TimeSpan UnusedAfter = TimeSpan.FromMinutes(10);

    public async Task<SystemStatus> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        BackupStates backups = await store.GetBackupsAsync(cancellationToken);
        int stuck = await store.CountPhotoFileDeletionsAsync(now - StuckAfter, cancellationToken);
        StorageSpace? disk = space.Read();

        SignInCodeState codes = await store.GetSignInCodesAsync(now.AddDays(-1), now - SendingTime, now - UnusedAfter, cancellationToken);

        List<SystemProblem> problems = [];
        if (codes.FailedPhones >= MinimumFailedPhones)
            problems.Add(SystemProblem.SignInCodesFailing);
        if (codes.UnusedPhones >= MinimumUnusedPhones)
            problems.Add(SystemProblem.SignInCodesUnused);
        if (codes.UnusedNewNumberCodes >= limits.UnusedNewNumberCodes)
            problems.Add(SystemProblem.SignInCodesWasted);
        AddBackupProblem(backups.Database, SystemProblem.DatabaseBackupMissing, SystemProblem.DatabaseBackupLate);
        AddBackupProblem(backups.Photos, SystemProblem.PhotoBackupMissing, SystemProblem.PhotoBackupLate);
        // The script records the epoch until the first copy has arrived.
        DateTimeOffset? outsideAt = backups.Outside is { } outside && outside.SucceededAt > DateTimeOffset.UnixEpoch ? outside.SucceededAt : null;
        if (now > backups.Outside?.DueAt)
            problems.Add(outsideAt is null ? SystemProblem.OutsideCopyMissing : SystemProblem.OutsideCopyLate);
        if (disk is not null && (disk.FreeBytes < MinimumFreeBytes || disk.FreeBytes < disk.TotalBytes * MinimumFreeShare))
            problems.Add(SystemProblem.DiskAlmostFull);
        if (stuck > 0)
            problems.Add(SystemProblem.PhotoFilesStuck);

        return new SystemStatus(problems, backups.Database?.SucceededAt, backups.Photos?.SucceededAt, disk, stuck, codes, outsideAt);

        void AddBackupProblem(BackupState? state, SystemProblem missing, SystemProblem late)
        {
            if (state is null)
                problems.Add(missing);
            else if (now > state.DueAt)
                problems.Add(late);
        }
    }
}
