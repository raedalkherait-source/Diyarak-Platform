namespace Diyarak.Market.Application.Photos;

/// <summary>
/// Photo files that must go, by storage key (ADR-0116). A key is queued in the same transaction that
/// deletes the photo's row, so a file the storage refuses to delete now is not forgotten. An upload
/// queues its key before it saves the file, and recording the photo takes the key out again.
/// </summary>
public interface IPhotoFileDeletionStore
{
    public Task AddAsync(string storageKey, DateTimeOffset queuedAt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Keys queued before <paramref name="queuedBefore"/>, in key order after <paramref name="afterKey"/>.
    /// A key a photo still uses is never among them.
    /// </summary>
    public Task<IReadOnlyList<string>> ListAsync(
        DateTimeOffset queuedBefore,
        string? afterKey,
        int take,
        CancellationToken cancellationToken = default);

    public Task RemoveAsync(string storageKey, CancellationToken cancellationToken = default);
}

/// <summary>Deletes queued photo files, and takes them out of the queue once they are gone.</summary>
public sealed class PhotoFileRemover(IPhotoFileDeletionStore queue, IListingPhotoStorage storage)
{
    /// <summary>
    /// Tries every file, even after a cancelled request or an error on another one: the rows are gone
    /// and the request cannot be repeated. What fails stays queued for <see cref="RetryPhotoFileDeletionsUseCase"/>.
    /// </summary>
    /// <returns>How many files failed.</returns>
    public async Task<int> RemoveAsync(IEnumerable<string> storageKeys)
    {
        ArgumentNullException.ThrowIfNull(storageKeys);
        int failed = 0;

        foreach (string key in storageKeys)
        {
            try
            {
                await storage.DeleteAsync(key, CancellationToken.None);
                await queue.RemoveAsync(key, CancellationToken.None);
            }
            catch (Exception)
            {
                failed++;
            }
        }

        return failed;
    }
}

public sealed record PhotoFileRetry(int Deleted, int Failed);

/// <summary>Tries again to delete the photo files that are still queued.</summary>
public sealed class RetryPhotoFileDeletionsUseCase(
    IPhotoFileDeletionStore queue,
    PhotoFileRemover remover,
    TimeProvider timeProvider)
{
    public const int BatchSize = 500;

    /// <summary>Far longer than an upload takes from saving its file to recording the photo.</summary>
    public static readonly TimeSpan Delay = TimeSpan.FromHours(1);

    public async Task<PhotoFileRetry> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset queuedBefore = timeProvider.GetUtcNow() - Delay;
        int deleted = 0, failed = 0;
        string? afterKey = null;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<string> keys = await queue.ListAsync(queuedBefore, afterKey, BatchSize, cancellationToken);
            int failedNow = await remover.RemoveAsync(keys);
            failed += failedNow;
            deleted += keys.Count - failedNow;

            if (keys.Count < BatchSize)
                return new PhotoFileRetry(deleted, failed);

            afterKey = keys[^1];
        }
    }
}
