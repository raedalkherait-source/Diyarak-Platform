using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlReviewRepository(PlatformDbContext db) : IReviewRepository
{
    public async Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var record = await db.MarketReviews
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        return record is null ? null : record.ToReview();
    }

    public async Task<Review?> FindByAuthorAndSubjectAsync(
        Guid authorUserId, Guid subjectId, CancellationToken cancellationToken)
    {
        var record = await db.MarketReviews
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.AuthorUserId == authorUserId && r.SubjectId == subjectId, cancellationToken);

        return record is null ? null : record.ToReview();
    }

    public async Task<IReadOnlyList<Review>> ListBySubjectAsync(
        Guid subjectId, int offset, int take, CancellationToken cancellationToken)
    {
        var records = await db.ShownReviews()
            .Where(r => r.SubjectId == subjectId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .Skip(offset)
            .Take(take)
            .ToListAsync(cancellationToken);

        return records.Select(record => record.ToReview()).ToArray();
    }

    public async Task<(double Average, int Count)?> GetSubjectAverageAsync(
        Guid subjectId, CancellationToken cancellationToken)
    {
        var stats = await db.ShownReviews()
            .Where(r => r.SubjectId == subjectId)
            .GroupBy(_ => 1)
            .Select(g => new { Average = g.Average(r => (double)r.Rating), Count = g.Count() })
            .FirstOrDefaultAsync(cancellationToken);

        if (stats is null || stats.Count == 0)
            return null;

        return (stats.Average, stats.Count);
    }

    public async Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken)
    {
        await AdvisoryLock.HoldAsync(db, $"market.review_author:{authorUserId:D}", cancellationToken);
        return await db.MarketReviews.CountAsync(review => review.AuthorUserId == authorUserId && review.CreatedAt > since, cancellationToken);
    }

    public Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken) =>
        db.TryInsertAsync(FromDomain(review), cancellationToken);

    public async Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken)
    {
        MarketReviewRecord? record = await db.MarketReviews.FirstOrDefaultAsync(row => row.Id == review.Id, cancellationToken);
        if (record is null) return false;
        record.Reply = review.Reply?.Text;
        record.RepliedAt = review.Reply?.CreatedAt;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.LostRace())
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<bool> TryDeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        // Its reports go with it (ADR-0102).
        await db.RemoveReviewsAsync(db.MarketReviews.Where(review => review.Id == id), cancellationToken);

        try
        {
            return await db.SaveChangesAsync(cancellationToken) > 0;
        }
        catch (DbUpdateException exception) when (exception.LostRace())
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    private static MarketReviewRecord FromDomain(Review review) => new()
    {
        Id = review.Id,
        AuthorUserId = review.AuthorUserId,
        SubjectId = review.SubjectId,
        SubjectType = (int)review.SubjectType,
        Rating = review.Rating,
        Comment = review.Comment,
        CreatedAt = review.CreatedAt,
    };
}

internal static class ReviewVisibility
{
    /// <summary>
    /// Reviews of an account that moderators stopped are neither shown nor counted for as long as it is stopped (ADR-0322). Nothing is
    /// stored for that, so they are back when the stop ends.
    /// </summary>
    internal static IQueryable<MarketReviewRecord> ShownReviews(this PlatformDbContext db) =>
        db.MarketReviews.AsNoTracking().Where(review => !db.MarketPublishingStops.Any(stop => stop.UserId == review.AuthorUserId));
}
