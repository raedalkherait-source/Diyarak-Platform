using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlReviewNewsQuery(PlatformDbContext db) : IReviewNewsQuery
{
    public async Task<ReviewNews> ListAsync(Guid userId, DateTimeOffset since, int take, CancellationToken cancellationToken = default)
    {
        // Ids are unique across both tables, so the profile alone says what a review is about.
        var profiles = db.MarketContractors.AsNoTracking()
            .Where(contractor => contractor.IsPublished)
            .Select(contractor => new { contractor.Id, contractor.OwnerUserId, contractor.Name })
            .Concat(db.MarketAgencies.AsNoTracking()
                .Where(agency => agency.SuspensionReason == null && agency.ReviewRequestedAt == null)
                .Select(agency => new { agency.Id, agency.OwnerUserId, agency.Name }));

        IQueryable<MarketReviewRecord> shown = db.ShownReviews();
        var received = await profiles
            .Where(profile => profile.OwnerUserId == userId)
            .Join(
                shown.Where(review => review.CreatedAt >= since && review.Reply == null),
                profile => profile.Id,
                review => review.SubjectId,
                (profile, review) => new { Review = review, profile.Name })
            .OrderByDescending(row => row.Review.CreatedAt)
            .ThenBy(row => row.Review.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        var answers = await db.MarketReviews.AsNoTracking()
            .Where(review => review.AuthorUserId == userId && review.RepliedAt >= since)
            .Join(profiles, review => review.SubjectId, profile => profile.Id, (review, profile) => new { Review = review, profile.Name })
            .OrderByDescending(row => row.Review.RepliedAt)
            .ThenBy(row => row.Review.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new ReviewNews(
            [.. received.Select(row => ToItem(row.Review, row.Name, row.Review.CreatedAt))],
            [.. answers.Select(row => ToItem(row.Review, row.Name, row.Review.RepliedAt!.Value))]);
    }

    private static ReviewNewsItem ToItem(MarketReviewRecord review, string name, DateTimeOffset at) =>
        new(review.Id, (ReviewSubjectType)review.SubjectType, review.SubjectId, name, review.Rating, at);
}
