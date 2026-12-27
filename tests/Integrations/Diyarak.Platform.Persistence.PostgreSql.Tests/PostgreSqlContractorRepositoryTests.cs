using Diyarak.Market.Company;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlContractorRepositoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Delete_removes_the_profile_with_its_reviews_only()
    {
        string database = Guid.NewGuid().ToString();
        Guid deleted = Guid.NewGuid();
        Guid kept = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketContractors.Add(Contractor(deleted));
            context.MarketContractors.Add(Contractor(kept));
            context.MarketReviews.Add(Review(deleted, ReviewSubjectType.Contractor));
            context.MarketReviews.Add(Review(deleted, ReviewSubjectType.Contractor));
            context.MarketReviews.Add(Review(kept, ReviewSubjectType.Contractor));
            // An agency review that happens to carry the same id is about something else.
            context.MarketReviews.Add(Review(deleted, ReviewSubjectType.Agency));
            ReviewReportSeeding.ReportEveryReview(context);
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = Create(database))
            Assert.NotNull(await new PostgreSqlContractorRepository(context).TryDeleteAsync(deleted, expectedVersion: 2));

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal([kept], await context.MarketContractors.Select(row => row.Id).ToListAsync());
            var reviews = await context.MarketReviews
                .Select(row => new { row.SubjectId, row.SubjectType })
                .ToListAsync();
            Assert.Equal(2, reviews.Count);
            Assert.Contains(new { SubjectId = kept, SubjectType = (int)ReviewSubjectType.Contractor }, reviews);
            Assert.Contains(new { SubjectId = deleted, SubjectType = (int)ReviewSubjectType.Agency }, reviews);
            await ReviewReportSeeding.AssertReportsMatchReviewsAsync(context);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Stale_version_deletes_nothing(long expectedVersion)
    {
        string database = Guid.NewGuid().ToString();
        Guid contractor = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketContractors.Add(Contractor(contractor));
            context.MarketReviews.Add(Review(contractor, ReviewSubjectType.Contractor));
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = Create(database))
            Assert.Null(await new PostgreSqlContractorRepository(context).TryDeleteAsync(contractor, expectedVersion));

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal(1, await context.MarketContractors.CountAsync());
            Assert.Equal(1, await context.MarketReviews.CountAsync());
        }
    }

    [Fact]
    public async Task Missing_profile_is_reported_as_not_deleted()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());

        Assert.Null(await new PostgreSqlContractorRepository(context).TryDeleteAsync(Guid.NewGuid(), 1));
    }

    private static MarketContractorRecord Contractor(Guid id) =>
        new()
        {
            Id = id,
            OwnerUserId = Guid.NewGuid(),
            Version = 2,
            Name = "مقاول",
            Governorate = "Damascus",
            Specialty = (int)ContractorSpecialty.GeneralConstruction,
            Phone = "+963912345678",
            CreatedAt = Now,
        };

    private static MarketReviewRecord Review(Guid subjectId, ReviewSubjectType subjectType) =>
        new()
        {
            Id = Guid.NewGuid(),
            AuthorUserId = Guid.NewGuid(),
            SubjectId = subjectId,
            SubjectType = (int)subjectType,
            Rating = 4,
            CreatedAt = Now,
        };

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
