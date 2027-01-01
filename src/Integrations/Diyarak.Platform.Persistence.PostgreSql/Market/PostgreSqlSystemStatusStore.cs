using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlSystemStatusStore(PlatformDbContext context) : ISystemStatusStore
{
    public async Task<BackupStates> GetBackupsAsync(CancellationToken cancellationToken = default)
    {
        List<MarketBackupStateRecord> records = await context.MarketBackupStates.AsNoTracking().ToListAsync(cancellationToken);
        return new BackupStates(
            Find(MarketBackupStateRecord.Database),
            Find(MarketBackupStateRecord.Photos),
            Find(MarketBackupStateRecord.Outside),
            Find(MarketBackupStateRecord.Update),
            Find(MarketBackupStateRecord.Monitor),
            Find(MarketBackupStateRecord.Verified));

        BackupState? Find(string kind) =>
            records.SingleOrDefault(record => string.Equals(record.Kind, kind, StringComparison.Ordinal)) is { } record
                ? new BackupState(record.SucceededAt, record.DueAt)
                : null;
    }

    public Task RecordSiteMonitorVisitAsync(DateTimeOffset at, DateTimeOffset dueAt, CancellationToken cancellationToken = default) =>
        context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO market.backup_states (kind, succeeded_at, due_at) VALUES ({MarketBackupStateRecord.Monitor}, {at}, {dueAt})
            ON CONFLICT (kind) DO UPDATE SET succeeded_at = EXCLUDED.succeeded_at, due_at = EXCLUDED.due_at
            """,
            cancellationToken);

    public Task<int> CountPhotoFileDeletionsAsync(DateTimeOffset queuedBefore, CancellationToken cancellationToken = default) =>
        context.MarketPhotoFileDeletions.CountAsync(
            record => record.QueuedAt < queuedBefore &&
                !context.MarketListingPhotos.Any(photo => photo.StorageKey == record.StorageKey) &&
                !context.MarketProjectPhotos.Any(photo => photo.StorageKey == record.StorageKey) &&
                !context.MarketContractorPhotos.Any(photo => photo.StorageKey == record.StorageKey),
            cancellationToken);

    public Task<int> CountUnusedNewAddressCodesAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
        context.EmailVerificationChallenges.AsNoTracking().UnusedByNewAddresses(context).CountAsync(code => code.IssuedAt >= since, cancellationToken);

    public async Task<SignInCodeState> GetSignInCodesAsync(DateTimeOffset since, DateTimeOffset sentBefore, DateTimeOffset usableBefore, CancellationToken cancellationToken = default)
    {
        IQueryable<EmailVerificationChallengeRecord> codes = context.EmailVerificationChallenges.AsNoTracking();

        DateTimeOffset lastSent = await codes
            .Where(code => !code.DeliveryFailed && !code.AddressRefused && (code.IssuedAt < sentBefore || code.ConsumedAt != null))
            .MaxAsync(code => (DateTimeOffset?)code.IssuedAt, cancellationToken) ?? DateTimeOffset.MinValue;
        DateTimeOffset lastUsed = await codes
            .Where(code => code.ConsumedAt != null)
            .MaxAsync(code => (DateTimeOffset?)code.IssuedAt, cancellationToken) ?? DateTimeOffset.MinValue;

        return new SignInCodeState(
            await codes
                .Where(code => code.DeliveryFailed && code.IssuedAt > lastSent)
                .Select(code => code.Email).Distinct().CountAsync(cancellationToken),
            await codes
                .Where(code => !code.DeliveryFailed && !code.AddressRefused && code.IssuedAt > lastUsed && code.IssuedAt < usableBefore)
                .Select(code => code.Email).Distinct().CountAsync(cancellationToken),
            await codes
                .UnusedByNewAddresses(context)
                .CountAsync(code => code.IssuedAt >= since && code.IssuedAt < usableBefore, cancellationToken),
            await codes
                .Where(code => code.AddressRefused && code.IssuedAt > lastSent)
                .Select(code => code.Email).Distinct().CountAsync(cancellationToken));
    }
}
