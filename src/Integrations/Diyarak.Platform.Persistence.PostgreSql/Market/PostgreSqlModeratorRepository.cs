using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlModeratorRepository(PlatformDbContext db) : IModeratorRepository
{
    public Task<bool> IsModeratorAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.MarketModerators.AsNoTracking().AnyAsync(moderator => moderator.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<ModeratorItem>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.MarketModerators.AsNoTracking()
            .OrderBy(moderator => moderator.AddedAt)
            .ThenBy(moderator => moderator.UserId)
            .Select(moderator => new
            {
                Record = moderator,
                Phone = db.PhoneAccounts
                    .Where(account => account.UserId == moderator.UserId)
                    .OrderBy(account => account.CreatedAt)
                    .Select(account => account.PhoneNumber)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new ModeratorItem(
            new Moderator(row.Record.UserId, row.Record.AddedAt, row.Record.AddedByUserId),
            row.Phone))];
    }

    public Task<bool> TryAddAsync(Moderator moderator, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(moderator);

        return db.TryInsertAsync(
            new MarketModeratorRecord
            {
                UserId = moderator.UserId,
                AddedAt = moderator.AddedAt,
                AddedByUserId = moderator.AddedByUserId,
            },
            cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        int removed = await db.MarketModerators
            .Where(moderator => moderator.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
        return removed == 1;
    }
}
