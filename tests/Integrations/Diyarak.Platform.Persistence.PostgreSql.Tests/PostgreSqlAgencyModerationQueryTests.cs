using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlAgencyModerationQueryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Lists_agencies_by_name_with_owner_email_and_the_package_that_sets_the_quota()
    {
        string database = Guid.NewGuid().ToString();
        Guid ownerA = Guid.NewGuid();
        Guid ownerB = Guid.NewGuid();
        Guid alpha = Guid.NewGuid();
        Guid beta = Guid.NewGuid();
        Guid gamma = Guid.NewGuid();
        Guid effective = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketAgencies.AddRange(
                Agency(beta, ownerB, "ب مكتب", AgencyVerificationStatus.Verified),
                Agency(alpha, ownerA, "أ مكتب", AgencyVerificationStatus.Pending),
                Agency(gamma, Guid.NewGuid(), "ج مكتب", AgencyVerificationStatus.None));
            context.EmailAccounts.AddRange(
                new EmailAccountRecord { Email = "u963944000010@example.test", UserId = ownerA, CreatedAt = Now },
                new EmailAccountRecord { Email = "u963944000020@example.test", UserId = ownerB, CreatedAt = Now });
            context.MarketAgencyPackages.AddRange(
                Package(alpha, 20, Now.AddDays(10)),
                Package(alpha, 50, Now.AddDays(20)),
                Package(alpha, 50, Now.AddDays(30), id: effective),
                Package(alpha, 40, Now.AddDays(50)),
                Package(alpha, 90, Now.AddDays(60), revoked: true),
                Package(alpha, 70, Now.AddDays(-1)),
                Package(beta, 10, Now.AddDays(-5)));
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        var query = new PostgreSqlAgencyModerationQuery(reader);
        AgencyForModerationPage first = await query.SearchAsync(null, null, Now, 0, 2);
        Assert.Equal(effective, (await new PostgreSqlAgencyPackageRepository(reader).FindActiveByAgencyAsync(alpha, Now))!.Id);
        AgencyForModerationPage second = await query.SearchAsync(null, null, Now, 2, 2);

        Assert.True(first.HasMore);
        Assert.Equal([alpha, beta], first.Items.Select(item => item.Agency.Id));
        Assert.Equal("u963944000010@example.test", first.Items[0].OwnerEmail);
        Assert.Equal((effective, 50), (first.Items[0].ActivePackage!.Id, first.Items[0].ActivePackage!.ListingQuota));
        Assert.Equal(AgencyVerificationStatus.Pending, first.Items[0].Agency.VerificationStatus);
        Assert.Null(first.Items[1].ActivePackage);

        Assert.False(second.HasMore);
        AgencyForModeration orphan = Assert.Single(second.Items);
        Assert.Equal(gamma, orphan.Agency.Id);
        Assert.Null(orphan.OwnerEmail);
    }

    [Fact]
    public async Task Finds_an_agency_by_its_owner_email_or_id()
    {
        string database = Guid.NewGuid().ToString();
        Guid owner = Guid.NewGuid();
        Guid agencyId = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            context.MarketAgencies.AddRange(
                Agency(agencyId, owner, "مكتب الشام", AgencyVerificationStatus.Verified),
                Agency(Guid.NewGuid(), Guid.NewGuid(), "مكتب آخر", AgencyVerificationStatus.None));
            context.EmailAccounts.Add(new EmailAccountRecord { Email = "u963944000030@example.test", UserId = owner, CreatedAt = Now });
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext reader = Create(database);
        var query = new PostgreSqlAgencyModerationQuery(reader);

        AgencyForModerationPage byEmail = await query.SearchAsync(null, "u963944000030@example.test", Now, 0, 50);
        Assert.Equal(agencyId, Assert.Single(byEmail.Items).Agency.Id);
        Assert.Empty((await query.SearchAsync(null, "u963944000099@example.test", Now, 0, 50)).Items);

        AgencyForModeration? found = await query.FindAsync(agencyId, Now);
        Assert.Equal(("مكتب الشام", "u963944000030@example.test"), (found?.Agency.Name, found?.OwnerEmail));
        Assert.Null(await query.FindAsync(Guid.NewGuid(), Now));
    }

    [Fact]
    public void Name_search_is_a_case_insensitive_contains_with_like_wildcards_escaped()
    {
        using var context = new PlatformDbContext(
            new DbContextOptionsBuilder<PlatformDbContext>().UseNpgsql("Host=localhost;Database=diyarak_agency_query_test").Options);
        var query = new PostgreSqlAgencyModerationQuery(context);

        string sql = query.Filter("50%_off", null).ToQueryString();

        Assert.Contains("ILIKE", sql, StringComparison.Ordinal);
        Assert.Contains(@"%50\%\_off%", sql, StringComparison.Ordinal);
    }

    private static MarketAgencyRecord Agency(Guid id, Guid owner, string name, AgencyVerificationStatus status) => new()
    {
        Id = id,
        OwnerUserId = owner,
        Version = 1,
        Name = name,
        City = "دمشق",
        VerificationStatus = (int)status,
    };

    private static MarketAgencyPackageRecord Package(Guid agencyId, int quota, DateTimeOffset expiresAt, bool revoked = false, Guid? id = null) => new()
    {
        Id = id ?? Guid.NewGuid(),
        AgencyId = agencyId,
        ListingQuota = quota,
        ExpiresAt = expiresAt,
        CreatedAt = Now.AddDays(-2),
        IsRevoked = revoked,
        RevokedAt = revoked ? Now.AddDays(-1) : null,
    };

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
