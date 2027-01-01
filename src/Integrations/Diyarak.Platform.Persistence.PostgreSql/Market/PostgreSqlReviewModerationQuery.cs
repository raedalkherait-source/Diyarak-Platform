using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlReviewModerationQuery(PlatformDbContext db) : IReviewModerationQuery
{
    public async Task<ReviewModerationPage> ListRecentAsync(int skip, int take, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // One extra row tells whether an older page exists.
        IReadOnlyList<ReviewForModeration> rows = await ReadAsync(db, db.MarketReviews, skip, take + 1, cancellationToken);
        return new ReviewModerationPage([.. rows.Take(take)], rows.Count > take);
    }

    /// <summary>The newest first.</summary>
    internal static async Task<IReadOnlyList<ReviewForModeration>> ReadAsync(
        PlatformDbContext db,
        IQueryable<MarketReviewRecord> reviews,
        int skip,
        int take,
        CancellationToken cancellationToken)
    {
        var rows = await reviews.AsNoTracking()
            .OrderByDescending(record => record.CreatedAt)
            .ThenByDescending(record => record.Id)
            .Skip(skip)
            .Take(take)
            .Select(record => new
            {
                Record = record,
                SubjectName = record.SubjectType == (int)ReviewSubjectType.Agency
                    ? db.MarketAgencies.Where(agency => agency.Id == record.SubjectId).Select(agency => agency.Name).FirstOrDefault()
                    : db.MarketContractors.Where(contractor => contractor.Id == record.SubjectId).Select(contractor => contractor.Name).FirstOrDefault(),
                AuthorIsStopped = db.MarketPublishingStops.Any(stop => stop.UserId == record.AuthorUserId),
            })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new ReviewForModeration(row.Record.ToReview(), row.SubjectName, row.AuthorIsStopped))];
    }
}
