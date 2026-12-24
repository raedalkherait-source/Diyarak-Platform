using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

/// <summary>Checks that every path deleting reviews also deletes their reports (ADR-0102).</summary>
internal static class ReviewReportSeeding
{
    /// <summary>Adds one report for every review the context is about to save.</summary>
    public static void ReportEveryReview(PlatformDbContext context)
    {
        foreach (MarketReviewRecord review in context.ChangeTracker.Entries<MarketReviewRecord>().Select(entry => entry.Entity).ToList())
        {
            context.MarketReviewReports.Add(new MarketReviewReportRecord
            {
                Id = Guid.NewGuid(),
                ReviewId = review.Id,
                Reason = 1,
                CreatedAt = DateTimeOffset.UnixEpoch,
            });
        }
    }

    /// <summary>Reports are left for the reviews that are left, and for no others.</summary>
    public static async Task AssertReportsMatchReviewsAsync(PlatformDbContext context)
    {
        List<Guid> reviews = await context.MarketReviews.Select(review => review.Id).ToListAsync();
        List<Guid> reported = await context.MarketReviewReports.Select(report => report.ReviewId).ToListAsync();
        Assert.NotEmpty(reviews);
        Assert.Equal(reviews.Order(), reported.Order());
    }
}
