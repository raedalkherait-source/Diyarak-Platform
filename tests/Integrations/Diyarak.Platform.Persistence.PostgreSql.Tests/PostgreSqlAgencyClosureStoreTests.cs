using Diyarak.Market.Company;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlAgencyClosureStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Close_removes_the_agency_with_its_packages_projects_reviews_and_notices_only()
    {
        string database = Guid.NewGuid().ToString();
        Guid owner = Guid.NewGuid();
        Guid closing = Guid.NewGuid();
        Guid kept = Guid.NewGuid();
        Guid contractor = Guid.NewGuid();
        Guid listing = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            Seed(context, closing, owner);
            Seed(context, kept, Guid.NewGuid());
            context.MarketReviews.Add(Review(contractor, ReviewSubjectType.Contractor));
            context.MarketListings.Add(new MarketListingRecord { Id = listing, PublisherUserId = owner, SubjectId = Guid.NewGuid(), SubjectType = "Property", Status = 1, Version = 1 });
            context.MarketOwnerNotices.Add(new MarketOwnerNoticeRecord { Id = Guid.NewGuid(), SubjectId = listing, Kind = 1, RecordedAt = Now });
            ReviewReportSeeding.ReportEveryReview(context);
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = Create(database))
            Assert.True(await new PostgreSqlAgencyClosureStore(context).TryCloseAsync(closing, expectedVersion: 3));

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal([kept], await context.MarketAgencies.Select(row => row.Id).ToListAsync());
            Assert.Equal([kept], await context.MarketAgencyPackages.Select(row => row.AgencyId).ToListAsync());
            Assert.Equal([kept], await context.MarketOffPlanProjects.Select(row => row.AgencyId).ToListAsync());
            List<Guid> reviewed = await context.MarketReviews.Select(row => row.SubjectId).ToListAsync();
            Assert.Equal(2, reviewed.Count);
            Assert.Contains(kept, reviewed);
            Assert.Contains(contractor, reviewed);
            await ReviewReportSeeding.AssertReportsMatchReviewsAsync(context);

            // Listings belong to the owner, not the agency, and so do notices about them.
            Assert.Equal([listing], await context.MarketListings.Select(row => row.Id).ToListAsync());

            // The kept agency's two notices, about it and its package, and the listing's (ADR-0096).
            Guid keptPackage = await context.MarketAgencyPackages.Select(row => row.Id).SingleAsync();
            List<Guid> noticed = await context.MarketOwnerNotices.Select(row => row.SubjectId).ToListAsync();
            Assert.Equal(3, noticed.Count);
            Assert.Contains(kept, noticed);
            Assert.Contains(keptPackage, noticed);
            Assert.Contains(listing, noticed);
        }
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public async Task Stale_version_removes_nothing(long expectedVersion)
    {
        string database = Guid.NewGuid().ToString();
        Guid agency = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            Seed(context, agency, Guid.NewGuid());
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = Create(database))
            Assert.False(await new PostgreSqlAgencyClosureStore(context).TryCloseAsync(agency, expectedVersion));

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal(1, await context.MarketAgencies.CountAsync());
            Assert.Equal(1, await context.MarketAgencyPackages.CountAsync());
            Assert.Equal(1, await context.MarketOffPlanProjects.CountAsync());
            Assert.Equal(1, await context.MarketReviews.CountAsync());
            Assert.Equal(2, await context.MarketOwnerNotices.CountAsync());
        }
    }

    [Fact]
    public async Task Missing_agency_is_reported_as_not_closed()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());

        Assert.False(await new PostgreSqlAgencyClosureStore(context).TryCloseAsync(Guid.NewGuid(), 1));
    }

    private static void Seed(PlatformDbContext context, Guid agencyId, Guid ownerUserId)
    {
        Guid packageId = Guid.NewGuid();
        context.MarketAgencies.Add(new MarketAgencyRecord { Id = agencyId, OwnerUserId = ownerUserId, Version = 3, Name = "مكتب", City = "دمشق" });
        context.MarketAgencyPackages.Add(new MarketAgencyPackageRecord { Id = packageId, AgencyId = agencyId, ListingQuota = 50, CreatedAt = Now, ExpiresAt = Now.AddDays(30) });
        context.MarketOwnerNotices.Add(new MarketOwnerNoticeRecord { Id = Guid.NewGuid(), SubjectId = agencyId, Kind = 4, RecordedAt = Now });
        context.MarketOwnerNotices.Add(new MarketOwnerNoticeRecord { Id = Guid.NewGuid(), SubjectId = packageId, Kind = 6, RecordedAt = Now });
        context.MarketOffPlanProjects.Add(new MarketOffPlanProjectRecord { Id = Guid.NewGuid(), AgencyId = agencyId, Version = 1, Name = "مشروع", Governorate = "Damascus", District = "المزة", TotalUnits = 10, CreatedAt = Now });
        context.MarketReviews.Add(Review(agencyId, ReviewSubjectType.Agency));
    }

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
