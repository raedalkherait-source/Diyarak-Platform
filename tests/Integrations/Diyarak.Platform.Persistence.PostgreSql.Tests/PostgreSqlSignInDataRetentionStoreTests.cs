using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlSignInDataRetentionStoreTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Cutoff = Now.AddDays(-1);

    [Fact]
    public async Task Challenges_issued_before_the_cutoff_are_deleted_up_to_the_limit()
    {
        string database = Guid.NewGuid().ToString();
        EmailVerificationChallenge atCutoff = Challenge(Cutoff);
        EmailVerificationChallenge recent = Challenge(Now);

        await using (PlatformDbContext context = Create(database))
        {
            context.EmailVerificationChallenges.AddRange(
                Record(Challenge(Now.AddDays(-3))),
                Record(Challenge(Now.AddDays(-2))),
                Record(Challenge(Cutoff.AddTicks(-1))),
                Record(atCutoff),
                Record(recent));
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = Create(database))
        {
            var store = new PostgreSqlSignInDataRetentionStore(context);
            Assert.Equal(2, await store.DeleteChallengesIssuedBeforeAsync(Cutoff, limit: 2));
            Assert.Equal(1, await store.DeleteChallengesIssuedBeforeAsync(Cutoff, limit: 2));
            Assert.Equal(0, await store.DeleteChallengesIssuedBeforeAsync(Cutoff, limit: 2));
        }

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal(
                new[] { atCutoff.Id, recent.Id }.Order(),
                (await context.EmailVerificationChallenges.Select(challenge => challenge.Id).ToListAsync()).Order());
        }
    }

    [Fact]
    public async Task Sessions_that_ended_before_the_cutoff_are_deleted_and_the_rest_kept()
    {
        string database = Guid.NewGuid().ToString();
        UserSession active = Session(Now.AddDays(-1));
        UserSession signedOutLongAgo = Session(Now.AddDays(-10), revokedAt: Now.AddDays(-2));
        UserSession signedOutRecently = Session(Now.AddDays(-10), revokedAt: Now.AddHours(-1));
        UserSession expiredLongAgo = Session(Now.AddDays(-40));
        UserSession expiredRecently = Session(Now - UserSession.IdleLifetime - TimeSpan.FromHours(1));

        await using (PlatformDbContext context = Create(database))
        {
            var repository = new PostgreSqlUserSessionRepository(context);
            foreach (UserSession session in new[] { active, signedOutLongAgo, signedOutRecently, expiredLongAgo, expiredRecently })
                await repository.AddAsync(session);
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = Create(database))
        {
            var store = new PostgreSqlSignInDataRetentionStore(context);
            Assert.Equal(2, await store.DeleteSessionsEndedBeforeAsync(Cutoff, limit: 10));
            Assert.Equal(0, await store.DeleteSessionsEndedBeforeAsync(Cutoff, limit: 10));
        }

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal(
                new[] { active.Id, signedOutRecently.Id, expiredRecently.Id }.Order(),
                (await context.UserSessions.Select(session => session.Id).ToListAsync()).Order());
        }
    }

    [Fact]
    public async Task A_batch_another_instance_deleted_first_counts_as_none()
    {
        string database = Guid.NewGuid().ToString();

        await using (PlatformDbContext seed = Create(database))
        {
            seed.EmailVerificationChallenges.AddRange(Record(Challenge(Now.AddDays(-2))), Record(Challenge(Now.AddDays(-3))));
            await seed.SaveChangesAsync();
        }

        await using PlatformDbContext other = Create(database);
        var deletedByOther = new List<int>();
        await using PlatformDbContext context = Create(
            database,
            new BeforeSave(async () => deletedByOther.Add(
                await new PostgreSqlSignInDataRetentionStore(other).DeleteChallengesIssuedBeforeAsync(Cutoff, limit: 10))));

        Assert.Equal(0, await new PostgreSqlSignInDataRetentionStore(context).DeleteChallengesIssuedBeforeAsync(Cutoff, limit: 10));
        Assert.Equal(2, Assert.Single(deletedByOther));
        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(0, await context.EmailVerificationChallenges.CountAsync());
    }

    private static EmailVerificationChallenge Challenge(DateTimeOffset issuedAt) =>
        EmailVerificationChallenge.Issue(Guid.NewGuid(), EmailAddress.Create("u963912345678@example.test"), "hash", issuedAt, TimeSpan.FromMinutes(5));

    private static EmailVerificationChallengeRecord Record(EmailVerificationChallenge challenge) =>
        new()
        {
            Id = challenge.Id,
            Email = challenge.Email.Value,
            CodeHash = challenge.CodeHash,
            IssuedAt = challenge.IssuedAt,
            ExpiresAt = challenge.ExpiresAt,
        };

    private static UserSession Session(DateTimeOffset startedAt, DateTimeOffset? revokedAt = null)
    {
        var session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "hash", startedAt);
        if (revokedAt is { } at)
            session.Revoke(at);
        return session;
    }

    private static PlatformDbContext Create(string database, params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).AddInterceptors(interceptors).Options);

    /// <summary>Runs another instance's purge between loading the batch and deleting it.</summary>
    private sealed class BeforeSave(Func<Task> action) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            await action();
            return result;
        }
    }
}
