using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// Appends with its own <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>; callers run it
/// inside the market transaction, so the entry commits or rolls back with the decision.
/// </summary>
internal sealed class PostgreSqlModerationLog
    : IModerationLog
{
    private readonly PlatformDbContext _context;

    public PostgreSqlModerationLog(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task AppendAsync(
        ModerationLogEntry entry,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);

        _context.MarketModerationLog.Add(new MarketModerationLogRecord
        {
            Id = entry.Id,
            OccurredAt = entry.OccurredAt,
            ModeratorUserId = entry.ModeratorUserId,
            Action = (int)entry.Action,
            SubjectType = (int)entry.SubjectType,
            SubjectId = entry.SubjectId,
            Note = entry.Note,
            Details = entry.Details,
        });

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<ModerationLogPage> ListAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // One extra row tells whether an older page exists. A moderator has one phone account;
        // a deleted account leaves the entry without a phone number.
        var rows = await _context.MarketModerationLog.AsNoTracking()
            .OrderByDescending(record => record.OccurredAt)
            .ThenByDescending(record => record.Id)
            .Skip(skip)
            .Take(take + 1)
            .Select(record => new
            {
                Record = record,
                Phone = _context.PhoneAccounts
                    .Where(account => account.UserId == record.ModeratorUserId)
                    .OrderBy(account => account.CreatedAt)
                    .Select(account => account.PhoneNumber)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return new ModerationLogPage(
            [.. rows.Take(take).Select(row => new ModerationLogItem(
                new ModerationLogEntry(
                    row.Record.Id,
                    row.Record.OccurredAt,
                    row.Record.ModeratorUserId,
                    (ModerationLogAction)row.Record.Action,
                    (ModerationLogSubject)row.Record.SubjectType,
                    row.Record.SubjectId,
                    row.Record.Note,
                    row.Record.Details),
                row.Phone))],
            rows.Count > take);
    }
}
