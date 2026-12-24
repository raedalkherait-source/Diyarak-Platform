using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlReviewReportRepository(PlatformDbContext db) : IReviewReportRepository
{
    public async Task AddAsync(ReviewReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        db.MarketReviewReports.Add(new MarketReviewReportRecord
        {
            Id = report.Id,
            ReviewId = report.ReviewId,
            Reason = (int)report.Reason,
            Comment = report.Comment,
            CreatedAt = report.CreatedAt,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CountRecentAsync(Guid reviewId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.MarketReviewReports.AsNoTracking()
            .CountAsync(report => report.ReviewId == reviewId && report.CreatedAt >= since, cancellationToken);

    public async Task<int> DeleteByReviewAsync(Guid reviewId, CancellationToken cancellationToken = default)
    {
        List<MarketReviewReportRecord> open = await db.MarketReviewReports
            .Where(report => report.ReviewId == reviewId)
            .ToListAsync(cancellationToken);
        db.MarketReviewReports.RemoveRange(open);
        await db.SaveChangesAsync(cancellationToken);
        return open.Count;
    }

    public async Task<ReportedReviewPage> ListReportedAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // Only open reports are stored, so the table stays small. Reports of a review that no
        // longer exists are skipped by the join. One extra row tells whether another page exists.
        var rows = await db.MarketReviewReports.AsNoTracking()
            .GroupBy(report => report.ReviewId)
            .Select(group => new
            {
                ReviewId = group.Key,
                FirstReportedAt = group.Min(report => report.CreatedAt),
                ReportCount = group.Count(),
            })
            .Join(
                db.MarketReviews.AsNoTracking(),
                group => group.ReviewId,
                review => review.Id,
                (group, review) => new { group.FirstReportedAt, group.ReportCount, Record = review })
            .OrderBy(row => row.FirstReportedAt)
            .ThenBy(row => row.Record.Id)
            .Skip(skip)
            .Take(take + 1)
            .Select(row => new
            {
                row.Record,
                row.ReportCount,
                SubjectName = row.Record.SubjectType == (int)ReviewSubjectType.Agency
                    ? db.MarketAgencies.Where(agency => agency.Id == row.Record.SubjectId).Select(agency => agency.Name).FirstOrDefault()
                    : db.MarketContractors.Where(contractor => contractor.Id == row.Record.SubjectId).Select(contractor => contractor.Name).FirstOrDefault(),
                Latest = db.MarketReviewReports
                    .Where(report => report.ReviewId == row.Record.Id)
                    .OrderByDescending(report => report.CreatedAt)
                    .ThenByDescending(report => report.Id)
                    .Take(ReportedReview.MaximumReportsShown)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return new ReportedReviewPage(
            [.. rows.Take(take).Select(row => new ReportedReview(
                new ReviewForModeration(
                    Review.Restore(
                        row.Record.Id,
                        row.Record.AuthorUserId,
                        row.Record.SubjectId,
                        (ReviewSubjectType)row.Record.SubjectType,
                        row.Record.Rating,
                        row.Record.Comment,
                        row.Record.CreatedAt),
                    row.SubjectName),
                row.ReportCount,
                [.. row.Latest.Select(report => new ReviewReport(
                    report.Id,
                    report.ReviewId,
                    (ReviewReportReason)report.Reason,
                    report.Comment,
                    report.CreatedAt))]))],
            rows.Count > take);
    }
}

/// <summary>
/// Reviews have no foreign keys (ADR-0064), so every path that deletes reviews deletes their reports
/// in the same SaveChanges.
/// </summary>
internal static class ReviewRemoval
{
    internal static async Task RemoveReviewsAsync(
        this PlatformDbContext context,
        IQueryable<MarketReviewRecord> reviews,
        CancellationToken cancellationToken)
    {
        List<MarketReviewRecord> found = await reviews.ToListAsync(cancellationToken);
        if (found.Count == 0)
            return;

        List<Guid> ids = [.. found.Select(review => review.Id)];
        context.MarketReviews.RemoveRange(found);
        context.MarketReviewReports.RemoveRange(
            await context.MarketReviewReports
                .Where(report => ids.Contains(report.ReviewId))
                .ToListAsync(cancellationToken));
    }
}
