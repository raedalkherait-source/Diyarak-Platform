using Diyarak.Market.Application.Photos;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlPhotoFileDeletionStore(PlatformDbContext context) : IPhotoFileDeletionStore
{
    public async Task AddAsync(string storageKey, DateTimeOffset queuedAt, CancellationToken cancellationToken = default)
    {
        var record = new MarketPhotoFileDeletionRecord { StorageKey = storageKey, QueuedAt = queuedAt };
        context.MarketPhotoFileDeletions.Add(record);
        await SaveAndForgetAsync(record, cancellationToken);
    }

    public async Task<IReadOnlyList<string>> ListAsync(
        DateTimeOffset queuedBefore,
        string? afterKey,
        int take,
        CancellationToken cancellationToken = default)
    {
        IQueryable<MarketPhotoFileDeletionRecord> queued = context.MarketPhotoFileDeletions.AsNoTracking()
            .Where(record => record.QueuedAt < queuedBefore)
            .Where(record => !context.MarketListingPhotos.Any(photo => photo.StorageKey == record.StorageKey))
            .Where(record => !context.MarketProjectPhotos.Any(photo => photo.StorageKey == record.StorageKey))
            .Where(record => !context.MarketContractorPhotos.Any(photo => photo.StorageKey == record.StorageKey));

        if (afterKey is not null)
            queued = queued.Where(record => record.StorageKey.CompareTo(afterKey) > 0);

        return await queued
            .OrderBy(record => record.StorageKey)
            .Take(take)
            .Select(record => record.StorageKey)
            .ToListAsync(cancellationToken);
    }

    public async Task RemoveAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        MarketPhotoFileDeletionRecord? record = await context.MarketPhotoFileDeletions
            .SingleOrDefaultAsync(candidate => candidate.StorageKey == storageKey, cancellationToken);
        if (record is null)
            return;

        context.MarketPhotoFileDeletions.Remove(record);
        try
        {
            await SaveAndForgetAsync(record, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another instance deleted the file and took the key out already.
        }
    }

    private async Task SaveAndForgetAsync(MarketPhotoFileDeletionRecord record, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            context.Entry(record).State = EntityState.Detached;
        }
    }
}

internal static class PhotoFileDeletionQueueing
{
    /// <summary>Queues the files of photos being deleted; the caller saves both changes together.</summary>
    internal static List<MarketPhotoFileDeletionRecord> QueuePhotoFileDeletions(this PlatformDbContext context, IEnumerable<string> storageKeys)
    {
        DateTimeOffset now = TimeProvider.System.GetUtcNow();
        List<MarketPhotoFileDeletionRecord> records =
            [.. storageKeys.Select(key => new MarketPhotoFileDeletionRecord { StorageKey = key, QueuedAt = now })];
        context.MarketPhotoFileDeletions.AddRange(records);
        return records;
    }
}
