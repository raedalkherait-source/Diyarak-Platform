using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlReviewModerationQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Lists_all_reviews_newest_first_with_the_reviewed_name()
    {
        string database = Guid.NewGuid().ToString();
        Guid agencyId = Guid.NewGuid();
        Guid contractorId = Guid.NewGuid();
        Guid missingAgencyId = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketAgencies.Add(new MarketAgencyRecord { Id = agencyId, OwnerUserId = Guid.NewGuid(), Name = "مكتب الشام", City = "دمشق" });
            context.MarketContractors.Add(new MarketContractorRecord { Id = contractorId, OwnerUserId = Guid.NewGuid(), Name = "ورشة النور", Governorate = "Damascus", Specialty = 1, Phone = "+963944000003", IsPublished = true, CreatedAt = Now });
            context.MarketReviews.AddRange(
                Review(agencyId, (int)ReviewSubjectType.Agency, Now.AddMinutes(1), "سيء جداً"),
                Review(contractorId, (int)ReviewSubjectType.Contractor, Now.AddMinutes(3), null),
                Review(missingAgencyId, (int)ReviewSubjectType.Agency, Now.AddMinutes(2), "مكتب محذوف"));
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        var query = new PostgreSqlReviewModerationQuery(reader);
        ReviewModerationPage first = await query.ListRecentAsync(0, 2);
        ReviewModerationPage second = await query.ListRecentAsync(2, 2);

        Assert.True(first.HasMore);
        Assert.Equal(["ورشة النور", null], first.Items.Select(item => item.SubjectName));
        Assert.Equal(ReviewSubjectType.Contractor, first.Items[0].Review.SubjectType);
        Assert.Equal(missingAgencyId, first.Items[1].Review.SubjectId);

        Assert.False(second.HasMore);
        ReviewForModeration oldest = Assert.Single(second.Items);
        Assert.Equal(("مكتب الشام", "سيء جداً", 2), (oldest.SubjectName, oldest.Review.Comment, oldest.Review.Rating));
    }

    private static MarketReviewRecord Review(Guid subjectId, int subjectType, DateTimeOffset createdAt, string? comment) => new()
    {
        Id = Guid.NewGuid(),
        AuthorUserId = Guid.NewGuid(),
        SubjectId = subjectId,
        SubjectType = subjectType,
        Rating = 2,
        Comment = comment,
        CreatedAt = createdAt,
    };

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
