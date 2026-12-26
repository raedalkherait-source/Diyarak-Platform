using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlEndingPackageQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Only_packages_that_end_within_the_period_and_whose_owner_was_not_told_are_found()
    {
        await using var context = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        MarketAgencyPackageRecord Add(int endsInDays, int assignedDaysAgo = 30, Guid? agencyId = null, bool revoked = false)
        {
            var package = new MarketAgencyPackageRecord
            {
                Id = Guid.NewGuid(),
                AgencyId = agencyId ?? Guid.NewGuid(),
                ListingQuota = 10,
                ExpiresAt = Now.AddDays(endsInDays),
                CreatedAt = Now.AddDays(-assignedDaysAgo),
                IsRevoked = revoked,
                RevokedAt = revoked ? Now : null,
            };
            context.MarketAgencyPackages.Add(package);
            return package;
        }

        void Notice(Guid packageId, OwnerNoticeKind kind) => context.MarketOwnerNotices.Add(new MarketOwnerNoticeRecord
        {
            Id = Guid.NewGuid(),
            SubjectId = packageId,
            Kind = (int)kind,
            RecordedAt = Now.AddDays(-1),
            ProcessedAt = Now,
            Outcome = (int)OwnerNoticeOutcome.Sent,
        });

        MarketAgencyPackageRecord later = Add(endsInDays: 7);
        MarketAgencyPackageRecord sooner = Add(endsInDays: 2);
        Notice(sooner.Id, OwnerNoticeKind.AgencyPackageAssigned);
        Add(endsInDays: 8);
        Add(endsInDays: -1);
        Add(endsInDays: 3, revoked: true);
        Add(endsInDays: 5, assignedDaysAgo: 2);
        Notice(Add(endsInDays: 4).Id, OwnerNoticeKind.AgencyPackageEnding);

        // Followed by a longer package; the revoked one of another agency does not follow anything.
        Add(endsInDays: 60, agencyId: Add(endsInDays: 3).AgencyId);
        Add(endsInDays: 60, agencyId: later.AgencyId, revoked: true);
        await context.SaveChangesAsync();

        var query = new PostgreSqlEndingPackageQuery(context);

        Assert.Equal([sooner.Id, later.Id], await query.ListUnannouncedAsync(Now, Now.AddDays(7), Now.AddDays(-7), 10));
        Assert.Equal([sooner.Id], await query.ListUnannouncedAsync(Now, Now.AddDays(7), Now.AddDays(-7), 1));
    }
}
