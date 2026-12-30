using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>Administrators start and stop transfers, and signing in completes or stops them (ADR-0270).</summary>
internal sealed class PostgreSqlEmailTransferRepository(PlatformDbContext context) : IEmailTransferRepository, IAccountTransferRepository
{
    public async Task<EmailTransfer?> FindForEmailAsync(EmailAddress newEmail, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(newEmail);

        EmailTransferRecord? record = await context.EmailTransfers.AsNoTracking()
            .SingleOrDefaultAsync(transfer => transfer.NewEmail == newEmail.Value, cancellationToken);
        return record is null ? null : ToTransfer(record);
    }

    public Task CompleteAsync(EmailTransfer transfer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(transfer);

        // The commit finds no row, and fails, when the transfer was stopped meanwhile.
        context.EmailTransfers.Remove(ToRecord(transfer));
        return Task.CompletedTask;
    }

    public Task StopAsync(Guid userId, CancellationToken cancellationToken = default) => RemoveAsync(userId, cancellationToken);

    public async Task<IReadOnlyList<AccountTransferItem>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        DateTimeOffset expired = now - EmailTransfer.Lifetime;
        var rows = await context.EmailTransfers.AsNoTracking()
            .Where(transfer => transfer.RequestedAt > expired)
            .OrderBy(transfer => transfer.RequestedAt)
            .ThenBy(transfer => transfer.UserId)
            .Select(transfer => new
            {
                Record = transfer,
                OldEmail = context.EmailAccounts
                    .Where(account => account.UserId == transfer.UserId)
                    .Select(account => account.Email)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row =>
        {
            EmailTransfer transfer = ToTransfer(row.Record);
            return new AccountTransferItem(transfer.UserId, row.OldEmail, transfer.NewEmail.Value, transfer.RequestedAt, transfer.ReadyAt, transfer.ExpiresAt);
        })];
    }

    public Task<bool> TryAddAsync(Guid userId, EmailAddress newEmail, DateTimeOffset requestedAt, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(newEmail);
        return context.TryInsertAsync(ToRecord(new EmailTransfer(userId, newEmail, requestedAt)), cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await context.EmailTransfers.Where(transfer => transfer.UserId == userId).ExecuteDeleteAsync(cancellationToken) == 1;

    private static EmailTransfer ToTransfer(EmailTransferRecord record) =>
        new(record.UserId, EmailAddress.Create(record.NewEmail), record.RequestedAt);

    private static EmailTransferRecord ToRecord(EmailTransfer transfer) =>
        new() { UserId = transfer.UserId, NewEmail = transfer.NewEmail.Value, RequestedAt = transfer.RequestedAt };
}
