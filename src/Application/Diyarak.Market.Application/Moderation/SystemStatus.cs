namespace Diyarak.Market.Application.Moderation;

/// <summary>What the backup script recorded about its newest good backup of one kind (ADR-0119).</summary>
/// <param name="SucceededAt">When that backup was taken.</param>
/// <param name="DueAt">When the next backup should have succeeded at the latest.</param>
public sealed record BackupState(DateTimeOffset SucceededAt, DateTimeOffset DueAt);

public sealed record BackupStates(BackupState? Database, BackupState? Photos);

public sealed record StorageSpace(long FreeBytes, long TotalBytes);

public interface ISystemStatusStore
{
    public Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default);

    /// <summary>Photo files that were queued for deletion before <paramref name="queuedBefore"/> and are still there.</summary>
    public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default);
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
}

public sealed record SystemStatus(
    IReadOnlyList<SystemProblem> Problems,
    DateTimeOffset? DatabaseBackupAt,
    DateTimeOffset? PhotoBackupAt,
    StorageSpace? Space,
    int StuckPhotoFiles);

/// <summary>Collects what otherwise only the server's logs show, for the review panel.</summary>
public sealed class GetSystemStatusUseCase(ISystemStatusStore store, IStorageSpaceReader space, TimeProvider timeProvider)
{
    /// <summary>The disk is almost full below this share of free space, or below <see cref="MinimumFreeBytes"/>.</summary>
    public const double MinimumFreeShare = 0.1;

    public const long MinimumFreeBytes = 3L * 1024 * 1024 * 1024;

    /// <summary>A queued photo file has been tried at least twice by then (ADR-0116).</summary>
    public static readonly TimeSpan StuckAfter = TimeSpan.FromHours(4);

    public async Task<SystemStatus> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        BackupStates backups = await store.GetBackupsAsync(cancellationToken);
        int stuck = await store.CountPhotoFileDeletionsAsync(now - StuckAfter, cancellationToken);
        StorageSpace? disk = space.Read();

        List<SystemProblem> problems = [];
        AddBackupProblem(backups.Database, SystemProblem.DatabaseBackupMissing, SystemProblem.DatabaseBackupLate);
        AddBackupProblem(backups.Photos, SystemProblem.PhotoBackupMissing, SystemProblem.PhotoBackupLate);
        if (disk is not null && (disk.FreeBytes < MinimumFreeBytes || disk.FreeBytes < disk.TotalBytes * MinimumFreeShare))
            problems.Add(SystemProblem.DiskAlmostFull);
        if (stuck > 0)
            problems.Add(SystemProblem.PhotoFilesStuck);

        return new SystemStatus(problems, backups.Database?.SucceededAt, backups.Photos?.SucceededAt, disk, stuck);

        void AddBackupProblem(BackupState? state, SystemProblem missing, SystemProblem late)
        {
            if (state is null)
                problems.Add(missing);
            else if (now > state.DueAt)
                problems.Add(late);
        }
    }
}
