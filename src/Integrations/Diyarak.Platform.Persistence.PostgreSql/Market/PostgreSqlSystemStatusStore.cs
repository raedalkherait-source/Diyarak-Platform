using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlSystemStatusStore(PlatformDbContext context) : ISystemStatusStore
{
    public async Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default)
    {
        List<MarketBackupStateRecord> records = await context.MarketBackupStates.AsNoTracking().ToListAsync(cancellationToken);
        return new BackupStates(Find(MarketBackupStateRecord.Database), Find(MarketBackupStateRecord.Photos));

        BackupState? Find(string kind) =>
            records.SingleOrDefault(record => string.Equals(record.Kind, kind, StringComparison.Ordinal)) is { } record
                ? new BackupState(record.SucceededAt, record.DueAt)
                : null;
    }

    public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default) =>
        context.MarketPhotoFileDeletions.CountAsync(
            record => record.QueuedAt < queuedBefore &&
                !context.MarketListingPhotos.Any(photo => photo.StorageKey == record.StorageKey),
            cancellationToken);
}
