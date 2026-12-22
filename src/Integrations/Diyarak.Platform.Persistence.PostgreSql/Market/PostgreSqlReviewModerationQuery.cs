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
        var rows = await db.MarketReviews.AsNoTracking()
            .OrderByDescending(record => record.CreatedAt)
            .ThenByDescending(record => record.Id)
            .Skip(skip)
            .Take(take + 1)
            .Select(record => new
            {
                Record = record,
                SubjectName = record.SubjectType == (int)ReviewSubjectType.Agency
                    ? db.MarketAgencies.Where(agency => agency.Id == record.SubjectId).Select(agency => agency.Name).FirstOrDefault()
                    : db.MarketContractors.Where(contractor => contractor.Id == record.SubjectId).Select(contractor => contractor.Name).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return new ReviewModerationPage(
            [.. rows.Take(take).Select(row => new ReviewForModeration(
                Review.Restore(
                    row.Record.Id,
                    row.Record.AuthorUserId,
                    row.Record.SubjectId,
                    (ReviewSubjectType)row.Record.SubjectType,
                    row.Record.Rating,
                    row.Record.Comment,
                    row.Record.CreatedAt),
                row.SubjectName))],
            rows.Count > take);
    }
}
