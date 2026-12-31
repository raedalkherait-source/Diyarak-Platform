using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// Notices for owners about listings, agencies, packages and payments (ADR-0094, ADR-0096, ADR-0115). Writes with its own <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>;
/// <see cref="RecordAsync"/> runs inside the decision's transaction, so the notice commits or rolls back
/// with it.
/// </summary>
internal sealed class PostgreSqlOwnerNoticeOutbox
    : IOwnerNoticeOutbox
{
    private readonly PlatformDbContext _context;

    public PostgreSqlOwnerNoticeOutbox(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task RecordAsync(
        Guid subjectId,
        OwnerNoticeKind decision,
        DateTimeOffset recordedAt,
        CancellationToken cancellationToken = default)
    {
        MarketOwnerNoticeRecord? waiting = await _context.MarketOwnerNotices
            .SingleOrDefaultAsync(record => record.SubjectId == subjectId && record.ProcessedAt == null, cancellationToken);

        Apply(waiting, OwnerNoticeRules.Merge((OwnerNoticeKind?)waiting?.Kind, decision), subjectId, recordedAt);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The worker handled the waiting notice after it was read: the owner has been told
            // about it, so this decision starts a notice of its own.
            _context.Entry(waiting!).State = EntityState.Detached;
            Apply(null, OwnerNoticeRules.Merge(null, decision), subjectId, recordedAt);
            await _context.SaveChangesAsync(cancellationToken);
        }

        // The same run may send it next, and attaches it again to do so (ADR-0163).
        DetachAll([.. _context.MarketOwnerNotices.Local.Where(record => record.SubjectId == subjectId)]);
    }

    public async Task<int> ExpireAsync(
        DateTimeOffset recordedBefore,
        DateTimeOffset processedAt,
        CancellationToken cancellationToken = default)
    {
        List<MarketOwnerNoticeRecord> expired = await _context.MarketOwnerNotices
            .Where(record => record.ProcessedAt == null && record.RecordedAt < recordedBefore)
            .ToListAsync(cancellationToken);

        foreach (MarketOwnerNoticeRecord record in expired)
        {
            record.ProcessedAt = processedAt;
            record.Outcome = (int)OwnerNoticeOutcome.Expired;
        }

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // A decision replaced one of them meanwhile; the next run expires what is still old.
            DetachAll(expired);
            return 0;
        }

        DetachAll(expired);
        return expired.Count;
    }

    public async Task<IReadOnlyList<OwnerNotice>> ListWaitingAsync(
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        List<MarketOwnerNoticeRecord> records = await _context.MarketOwnerNotices.AsNoTracking()
            .Where(record => record.ProcessedAt == null)
            .OrderBy(record => record.RecordedAt)
            .ThenBy(record => record.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        return [.. records.Select(record => new OwnerNotice(record.Id, record.SubjectId, (OwnerNoticeKind)record.Kind, record.RecordedAt))];
    }

    public async Task<bool> TryCompleteAsync(
        OwnerNotice notice,
        OwnerNoticeOutcome outcome,
        DateTimeOffset processedAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notice);

        // Attach the notice as it was read: the update then applies only if it is still waiting with
        // the same kind.
        var record = new MarketOwnerNoticeRecord
        {
            Id = notice.Id,
            SubjectId = notice.SubjectId,
            Kind = (int)notice.Kind,
            RecordedAt = notice.RecordedAt,
        };
        _context.MarketOwnerNotices.Attach(record);
        record.ProcessedAt = processedAt;
        record.Outcome = (int)outcome;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        finally
        {
            _context.Entry(record).State = EntityState.Detached;
        }
    }

    public async Task SetOutcomeAsync(
        Guid noticeId,
        OwnerNoticeOutcome outcome,
        CancellationToken cancellationToken = default)
    {
        MarketOwnerNoticeRecord? record = await _context.MarketOwnerNotices
            .SingleOrDefaultAsync(item => item.Id == noticeId && item.ProcessedAt != null, cancellationToken);
        if (record is null)
            return;

        record.Outcome = (int)outcome;
        await _context.SaveChangesAsync(cancellationToken);
        _context.Entry(record).State = EntityState.Detached;
    }

    public async Task ReturnAsync(Guid noticeId, CancellationToken cancellationToken = default)
    {
        MarketOwnerNoticeRecord? record = await _context.MarketOwnerNotices
            .SingleOrDefaultAsync(item => item.Id == noticeId && item.ProcessedAt != null, cancellationToken);
        if (record is null)
            return;

        bool newer = await _context.MarketOwnerNotices
            .AnyAsync(item => item.SubjectId == record.SubjectId && item.ProcessedAt == null, cancellationToken);
        if (!newer)
        {
            record.ProcessedAt = null;
            record.Outcome = null;
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateException)
            {
                // A decision came in between: only one notice may wait for a subject.
            }
            finally
            {
                _context.Entry(record).State = EntityState.Detached;
            }
        }

        _context.Entry(record).State = EntityState.Detached;
        await SetOutcomeAsync(noticeId, OwnerNoticeOutcome.Outdated, cancellationToken);
    }

    private void Apply(
        MarketOwnerNoticeRecord? waiting,
        OwnerNoticeKind? merged,
        Guid subjectId,
        DateTimeOffset recordedAt)
    {
        if (merged is null)
        {
            if (waiting is not null)
                _context.MarketOwnerNotices.Remove(waiting);
        }
        else if (waiting is null)
        {
            _context.MarketOwnerNotices.Add(new MarketOwnerNoticeRecord
            {
                Id = Guid.NewGuid(),
                SubjectId = subjectId,
                Kind = (int)merged.Value,
                RecordedAt = recordedAt,
            });
        }
        else if (waiting.Kind != (int)merged.Value)
        {
            waiting.Kind = (int)merged.Value;
            waiting.RecordedAt = recordedAt;
        }
    }

    private void DetachAll(
        IEnumerable<MarketOwnerNoticeRecord> records)
    {
        foreach (MarketOwnerNoticeRecord record in records)
            _context.Entry(record).State = EntityState.Detached;
    }
}
