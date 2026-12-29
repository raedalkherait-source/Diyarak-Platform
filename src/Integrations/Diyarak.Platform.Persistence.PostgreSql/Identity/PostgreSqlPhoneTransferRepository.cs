using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>Administrators start and stop transfers, and signing in completes or stops them (ADR-0270).</summary>
internal sealed class PostgreSqlPhoneTransferRepository(PlatformDbContext context) : IPhoneTransferRepository, IAccountTransferRepository
{
    public async Task<PhoneTransfer?> FindForNumberAsync(PhoneNumber newNumber, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(newNumber);

        PhoneTransferRecord? record = await context.PhoneTransfers.AsNoTracking()
            .SingleOrDefaultAsync(transfer => transfer.NewPhoneNumber == newNumber.Value, cancellationToken);
        return record is null ? null : ToTransfer(record);
    }

    public Task CompleteAsync(PhoneTransfer transfer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        // The commit finds no row, and fails, when the transfer was stopped meanwhile.
        context.PhoneTransfers.Remove(ToRecord(transfer));
        return Task.CompletedTask;
    }

    public Task StopAsync(Guid userId, CancellationToken cancellationToken = default) => RemoveAsync(userId, cancellationToken);

    public async Task<IReadOnlyList<AccountTransferItem>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        DateTimeOffset expired = now - PhoneTransfer.Lifetime;
        var rows = await context.PhoneTransfers.AsNoTracking()
            .Where(transfer => transfer.RequestedAt > expired)
            .OrderBy(transfer => transfer.RequestedAt)
            .ThenBy(transfer => transfer.UserId)
            .Select(transfer => new
            {
                Record = transfer,
                OldNumber = context.PhoneAccounts
                    .Where(account => account.UserId == transfer.UserId)
                    .Select(account => account.PhoneNumber)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row =>
        {
            PhoneTransfer transfer = ToTransfer(row.Record);
            return new AccountTransferItem(transfer.UserId, row.OldNumber, transfer.NewNumber.Value, transfer.RequestedAt, transfer.ReadyAt, transfer.ExpiresAt);
        })];
    }

    public Task<bool> TryAddAsync(Guid userId, PhoneNumber newPhoneNumber, DateTimeOffset requestedAt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(newPhoneNumber);
        return context.TryInsertAsync(ToRecord(new PhoneTransfer(userId, newPhoneNumber, requestedAt)), cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.PhoneTransfers.Where(transfer => transfer.UserId == userId).ExecuteDeleteAsync(cancellationToken) == 1;

    private static PhoneTransfer ToTransfer(PhoneTransferRecord record) =>
        new(record.UserId, PhoneNumber.Create(record.NewPhoneNumber), record.RequestedAt);

    private static PhoneTransferRecord ToRecord(PhoneTransfer transfer) =>
        new() { UserId = transfer.UserId, NewPhoneNumber = transfer.NewNumber.Value, RequestedAt = transfer.RequestedAt };
}
