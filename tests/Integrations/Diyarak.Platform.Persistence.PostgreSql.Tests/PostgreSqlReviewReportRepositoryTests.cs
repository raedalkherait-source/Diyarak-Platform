using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlReviewReportRepositoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 24, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Lists_reported_reviews_longest_waiting_first_with_their_latest_reports()
    {
        string database = Guid.NewGuid().ToString();
        Guid agencyId = Guid.NewGuid();
        Guid contractorId = Guid.NewGuid();
        MarketReviewRecord early = Review(agencyId, ReviewSubjectType.Agency, "مكتب نصاب");
        MarketReviewRecord late = Review(contractorId, ReviewSubjectType.Contractor, null);
        MarketReviewRecord unreported = Review(agencyId, ReviewSubjectType.Agency, "جيد");

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketAgencies.Add(new MarketAgencyRecord { Id = agencyId, OwnerUserId = Guid.NewGuid(), Name = "مكتب الشام", City = "دمشق" });
            context.MarketContractors.Add(new MarketContractorRecord { Id = contractorId, OwnerUserId = Guid.NewGuid(), Name = "ورشة النور", Governorate = "Damascus", Specialty = 1, Phone = "+963944000001", IsPublished = true, CreatedAt = Now });
            context.MarketReviews.AddRange(early, late, unreported);

            // The early review has more reports than are shown; the late one was reported first
            // only after the early one.
            for (int i = 0; i < ReportedReview.MaximumReportsShown + 2; i++)
                context.MarketReviewReports.Add(Report(early.Id, Now.AddMinutes(i), i == ReportedReview.MaximumReportsShown + 1 ? "الأحدث" : null));
            context.MarketReviewReports.Add(Report(late.Id, Now.AddMinutes(1), null));

            // Reports of a review that is gone are skipped.
            context.MarketReviewReports.Add(Report(Guid.NewGuid(), Now.AddMinutes(-5), null));
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        var repository = new PostgreSqlReviewReportRepository(reader);
        ReportedReviewPage first = await repository.ListReportedAsync(0, 1);
        ReportedReviewPage second = await repository.ListReportedAsync(1, 1);

        Assert.True(first.HasMore);
        ReportedReview top = Assert.Single(first.Items);
        Assert.Equal((early.Id, "مكتب الشام", "مكتب نصاب"), (top.Review.Review.Id, top.Review.SubjectName, top.Review.Review.Comment));
        Assert.Equal(ReportedReview.MaximumReportsShown + 2, top.ReportCount);
        Assert.Equal(ReportedReview.MaximumReportsShown, top.LatestReports.Count);
        Assert.Equal("الأحدث", top.LatestReports[0].Comment);
        Assert.Equal(Now.AddMinutes(ReportedReview.MaximumReportsShown + 1), top.LatestReports[0].CreatedAt);
        Assert.Equal(Now.AddMinutes(2), top.LatestReports[^1].CreatedAt);

        Assert.False(second.HasMore);
        ReportedReview next = Assert.Single(second.Items);
        Assert.Equal((late.Id, "ورشة النور", ReviewSubjectType.Contractor, 1), (next.Review.Review.Id, next.Review.SubjectName, next.Review.Review.SubjectType, next.ReportCount));
        Assert.Equal(ReviewReportReason.Fake, Assert.Single(next.LatestReports).Reason);
    }

    [Fact]
    public async Task Adds_counts_recent_and_deletes_the_reports_of_one_review()
    {
        string database = Guid.NewGuid().ToString();
        Guid reviewId = Guid.NewGuid();
        Guid otherId = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            var repository = new PostgreSqlReviewReportRepository(context);
            await repository.AddAsync(new ReviewReport(Guid.NewGuid(), reviewId, ReviewReportReason.PersonalInformation, " رقم هاتف ", Now));
            await repository.AddAsync(new ReviewReport(Guid.NewGuid(), reviewId, ReviewReportReason.Abusive, null, Now.AddHours(-2)));
            await repository.AddAsync(new ReviewReport(Guid.NewGuid(), otherId, ReviewReportReason.Abusive, null, Now));
        }

        await using (PlatformDbContext context = Create(database))
        {
            MarketReviewReportRecord stored = await context.MarketReviewReports.SingleAsync(report => report.ReviewId == reviewId && report.CreatedAt == Now);
            Assert.Equal(((int)ReviewReportReason.PersonalInformation, "رقم هاتف"), (stored.Reason, stored.Comment));

            var repository = new PostgreSqlReviewReportRepository(context);
            Assert.Equal(1, await repository.CountRecentAsync(reviewId, Now.AddHours(-1)));
            Assert.Equal(2, await repository.CountRecentAsync(reviewId, Now.AddHours(-3)));
            Assert.Equal(2, await repository.DeleteByReviewAsync(reviewId));
            Assert.Equal(0, await repository.DeleteByReviewAsync(reviewId));
        }

        await using (PlatformDbContext context = Create(database))
            Assert.Equal([otherId], await context.MarketReviewReports.Select(report => report.ReviewId).ToListAsync());
    }

    [Fact]
    public async Task Deleting_a_review_deletes_its_reports_only()
    {
        string database = Guid.NewGuid().ToString();
        MarketReviewRecord deleted = Review(Guid.NewGuid(), ReviewSubjectType.Agency, "سيء");
        MarketReviewRecord kept = Review(Guid.NewGuid(), ReviewSubjectType.Agency, "جيد");

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketReviews.AddRange(deleted, kept);
            ReviewReportSeeding.ReportEveryReview(context);
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = Create(database))
            await new PostgreSqlReviewRepository(context).TryDeleteAsync(deleted.Id, CancellationToken.None);

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal([kept.Id], await context.MarketReviews.Select(review => review.Id).ToListAsync());
            await ReviewReportSeeding.AssertReportsMatchReviewsAsync(context);
        }
    }

    private static MarketReviewRecord Review(Guid subjectId, ReviewSubjectType subjectType, string? comment) => new()
    {
        Id = Guid.NewGuid(),
        AuthorUserId = Guid.NewGuid(),
        SubjectId = subjectId,
        SubjectType = (int)subjectType,
        Rating = 1,
        Comment = comment,
        CreatedAt = Now.AddDays(-1),
    };

    private static MarketReviewReportRecord Report(Guid reviewId, DateTimeOffset createdAt, string? comment) => new()
    {
        Id = Guid.NewGuid(),
        ReviewId = reviewId,
        Reason = (int)ReviewReportReason.Fake,
        Comment = comment,
        CreatedAt = createdAt,
    };

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
