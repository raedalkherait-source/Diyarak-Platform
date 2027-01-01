using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlEmailAuthenticationPersistenceTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    private static readonly EmailAddress Email =
        EmailAddress.Create("u963912345678@example.test");

    [Fact]
    public async Task Challenges_round_trip_and_latest_is_returned()
    {
        string database = Guid.NewGuid().ToString();

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlEmailVerificationChallengeRepository(context);
            await repository.AddAsync(CreateChallenge(Now));
            await repository.AddAsync(CreateChallenge(Now.AddMinutes(1)));
            await repository.AddAsync(
                EmailVerificationChallenge.Issue(
                    Guid.NewGuid(),
                    EmailAddress.Create("u963933333333@example.test"),
                    "other",
                    Now.AddMinutes(2),
                    TimeSpan.FromMinutes(5)));
            Assert.True(await new PostgreSqlIdentityUnitOfWork(context).SaveChangesAsync());
        }

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlEmailVerificationChallengeRepository(context);

            IReadOnlyList<EmailVerificationChallenge> sent = await repository.GetIssuedSinceAsync(Email, Now);

            Assert.Equal([Now.AddMinutes(1), Now], sent.Select(challenge => challenge.IssuedAt));
            Assert.Equal(Now.AddMinutes(6), sent[0].ExpiresAt);
            Assert.All(sent, challenge => Assert.Equal(Email, challenge.Email));
            Assert.Single(await repository.GetIssuedSinceAsync(Email, Now.AddSeconds(1)));
            Assert.Equal(2, await repository.CountIssuedSinceAsync(Email, Now));
            Assert.Equal(1, await repository.CountIssuedSinceAsync(Email, Now.AddSeconds(1)));
        }
    }

    [Fact]
    public async Task Sign_in_codes_are_counted_by_email_since_the_last_one_that_worked()
    {
        string database = Guid.NewGuid().ToString();
        DateTimeOffset sentBefore = Now.AddMinutes(-1);
        DateTimeOffset usableBefore = Now.AddMinutes(-10);

        async Task AddAsync(int email, int minutesAgo, bool failed = false, bool used = false, bool refused = false)
        {
            await using PlatformDbContext context = CreateContext(database);
            DateTimeOffset issued = Now.AddMinutes(-minutesAgo);
            await new PostgreSqlEmailVerificationChallengeRepository(context).AddAsync(
                EmailVerificationChallenge.Restore(
                    Guid.NewGuid(),
                    EmailAddress.Create($"user{email}@example.test"),
                    "hash",
                    issued,
                    issued.AddMinutes(5),
                    failedAttempts: 0,
                    used ? issued.AddSeconds(20) : null,
                    failed,
                    refused));
            Assert.True(await new PostgreSqlIdentityUnitOfWork(context).SaveChangesAsync());
        }

        async Task<SignInCodeState> CountAsync()
        {
            await using PlatformDbContext context = CreateContext(database);
            return await new PostgreSqlSystemStatusStore(context).GetSignInCodesAsync(Now.AddMinutes(-55), sentBefore, usableBefore);
        }

        Assert.Equal(new SignInCodeState(0, 0, 0), await CountAsync());

        // Before the last used code: not counted.
        await AddAsync(1, minutesAgo: 60, failed: true);
        await AddAsync(1, minutesAgo: 59);
        await AddAsync(2, minutesAgo: 50, used: true);
        // After it: two emails never used theirs (one asked twice), one code can still be used.
        await AddAsync(3, minutesAgo: 40);
        await AddAsync(3, minutesAgo: 39);
        await AddAsync(4, minutesAgo: 30);
        await AddAsync(5, minutesAgo: 9);
        Assert.Equal(new SignInCodeState(0, 2, 3), await CountAsync());

        // Two emails fail, one of them twice; a code of this minute proves nothing yet.
        await AddAsync(6, minutesAgo: 5, failed: true);
        await AddAsync(6, minutesAgo: 4, failed: true);
        await AddAsync(7, minutesAgo: 3, failed: true);
        await AddAsync(8, minutesAgo: 0);
        Assert.Equal(new SignInCodeState(2, 2, 3), await CountAsync());

        // A refused address neither proves that codes go out nor counts as one that nobody used.
        await AddAsync(10, minutesAgo: 30, refused: true);
        await AddAsync(10, minutesAgo: 2, refused: true);
        Assert.Equal(new SignInCodeState(2, 2, 3, 1), await CountAsync());

        // A code somebody used proves both, however new it is.
        await AddAsync(9, minutesAgo: 0, used: true);
        Assert.Equal(new SignInCodeState(0, 0, 3), await CountAsync());

        // An address that got an account no longer counts as new, also for the hourly limit.
        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlEmailVerificationChallengeRepository(context);
            Assert.Equal(5, await repository.CountUnusedByNewAddressesSinceAsync(Now.AddMinutes(-55)));
            Assert.Equal(5, await new PostgreSqlSystemStatusStore(context).CountUnusedNewAddressCodesAsync(Now.AddMinutes(-55)));
            Assert.Equal(1, await repository.CountUnusedByNewAddressesSinceAsync(Now));
            Assert.Equal(1, await new PostgreSqlSystemStatusStore(context).CountUnusedNewAddressCodesAsync(Now));

            var account = new EmailAccount(EmailAddress.Create("user3@example.test"), Guid.NewGuid(), Now);
            await new PostgreSqlEmailAccountRepository(context).AddAsync(account, new ExternalIdentity("https://issuer.test", account.UserId.ToString()));
            Assert.True(await new PostgreSqlIdentityUnitOfWork(context).SaveChangesAsync());
            Assert.Equal(3, await repository.CountUnusedByNewAddressesSinceAsync(Now.AddMinutes(-55)));
            Assert.Equal(3, await new PostgreSqlSystemStatusStore(context).CountUnusedNewAddressCodesAsync(Now.AddMinutes(-55)));
        }

        Assert.Equal(new SignInCodeState(0, 0, 1), await CountAsync());
    }

    [Fact]
    public async Task Update_persists_attempts_and_consumption()
    {
        string database = Guid.NewGuid().ToString();
        EmailVerificationChallenge challenge = CreateChallenge(Now);

        await using (PlatformDbContext context = CreateContext(database))
        {
            await new PostgreSqlEmailVerificationChallengeRepository(context).AddAsync(challenge);
            await context.SaveChangesAsync();
        }

        await using (PlatformDbContext context = CreateContext(database))
        {
            var repository = new PostgreSqlEmailVerificationChallengeRepository(context);
            EmailVerificationChallenge loaded = Assert.Single(await repository.GetIssuedSinceAsync(Email, Now));

            loaded.Attempt(codeMatches: false, Now);
            loaded.Attempt(codeMatches: true, Now.AddMinutes(1));
            await repository.UpdateAsync(loaded);

            Assert.True(await new PostgreSqlIdentityUnitOfWork(context).SaveChangesAsync());
        }

        await using (PlatformDbContext context = CreateContext(database))
        {
            EmailVerificationChallenge reloaded =
                Assert.Single(await new PostgreSqlEmailVerificationChallengeRepository(context).GetIssuedSinceAsync(Email, Now));

            Assert.Equal(1, reloaded.FailedAttempts);
            Assert.Equal(Now.AddMinutes(1), reloaded.ConsumedAt);
        }
    }

    [Fact]
    public async Task Concurrent_consumption_of_same_challenge_is_rejected()
    {
        string database = Guid.NewGuid().ToString();

        await using (PlatformDbContext context = CreateContext(database))
        {
            await new PostgreSqlEmailVerificationChallengeRepository(context).AddAsync(CreateChallenge(Now));
            await context.SaveChangesAsync();
        }

        await using PlatformDbContext first = CreateContext(database);
        await using PlatformDbContext second = CreateContext(database);

        var firstRepository = new PostgreSqlEmailVerificationChallengeRepository(first);
        var secondRepository = new PostgreSqlEmailVerificationChallengeRepository(second);

        EmailVerificationChallenge firstCopy = Assert.Single(await firstRepository.GetIssuedSinceAsync(Email, Now));
        EmailVerificationChallenge secondCopy = Assert.Single(await secondRepository.GetIssuedSinceAsync(Email, Now));

        Assert.Equal(EmailVerificationOutcome.Verified, firstCopy.Attempt(true, Now));
        Assert.Equal(EmailVerificationOutcome.Verified, secondCopy.Attempt(true, Now));

        await firstRepository.UpdateAsync(firstCopy);
        Assert.True(await new PostgreSqlIdentityUnitOfWork(first).SaveChangesAsync());

        // The second context loaded the challenge before it was consumed, so its update must
        // fail the concurrency check instead of signing in a second time.
        await secondRepository.UpdateAsync(secondCopy);
        Assert.False(await new PostgreSqlIdentityUnitOfWork(second).SaveChangesAsync());
    }

    [Fact]
    public async Task Account_creation_adds_mapping_resolved_by_existing_resolver()
    {
        string database = Guid.NewGuid().ToString();
        Guid userId = Guid.NewGuid();
        var tokenIdentity = new ExternalIdentity("https://auth.diyarak.test", userId.ToString("D"));

        await using (PlatformDbContext context = CreateContext(database))
        {
            await new PostgreSqlEmailAccountRepository(context).AddAsync(
                new EmailAccount(Email, userId, Now),
                tokenIdentity);
            Assert.True(await new PostgreSqlIdentityUnitOfWork(context).SaveChangesAsync());
        }

        await using (PlatformDbContext context = CreateContext(database))
        {
            EmailAccount? account = await new PostgreSqlEmailAccountRepository(context).FindAsync(Email);
            Assert.NotNull(account);
            Assert.Equal(userId, account!.UserId);
            Assert.Equal(Now, account.CreatedAt);

            Assert.Null(
                await new PostgreSqlEmailAccountRepository(context).FindAsync(
                    EmailAddress.Create("u963900000000@example.test")));

            Assert.Equal(
                userId,
                await new PostgreSqlExternalIdentityResolver(context).ResolveUserIdAsync(tokenIdentity));
        }
    }

    [Fact]
    public void Model_maps_email_tables_to_identity_schema_with_constraints()
    {
        var options =
            new DbContextOptionsBuilder<PlatformDbContext>()
                .UseNpgsql("Host=localhost;Database=diyarak_model_test")
                .Options;

        using var context = new PlatformDbContext(options);

        var challenge = context.Model.FindEntityType(typeof(EmailVerificationChallengeRecord))!;
        Assert.Equal("identity", challenge.GetSchema());
        Assert.Equal("email_verification_challenges", challenge.GetTableName());
        Assert.True(challenge.FindProperty(nameof(EmailVerificationChallengeRecord.FailedAttempts))!.IsConcurrencyToken);
        Assert.True(challenge.FindProperty(nameof(EmailVerificationChallengeRecord.ConsumedAt))!.IsConcurrencyToken);
        Assert.DoesNotContain(challenge.GetProperties(), property => property.Name == "Code");

        var account = context.Model.FindEntityType(typeof(EmailAccountRecord))!;
        Assert.Equal("identity", account.GetSchema());
        Assert.Equal("email_accounts", account.GetTableName());
        Assert.Equal(
            [nameof(EmailAccountRecord.Email)],
            account.FindPrimaryKey()!.Properties.Select(property => property.Name));
        Assert.Contains(
            account.GetIndexes(),
            index => index.IsUnique && index.Properties.Single().Name == nameof(EmailAccountRecord.UserId));
    }

    [Fact]
    public void Persistence_registers_email_authentication_ports()
    {
        var services = new ServiceCollection();
        services.AddPostgreSqlPersistence("Host=localhost;Database=diyarak_di_test");

        using ServiceProvider provider = services.BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        Assert.IsType<PostgreSqlEmailVerificationChallengeRepository>(
            scope.ServiceProvider.GetRequiredService<IEmailVerificationChallengeRepository>());
        Assert.IsType<PostgreSqlEmailAccountRepository>(
            scope.ServiceProvider.GetRequiredService<IEmailAccountRepository>());
        Assert.IsType<PostgreSqlIdentityUnitOfWork>(
            scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>());
    }

    private static EmailVerificationChallenge CreateChallenge(DateTimeOffset issuedAt) =>
        EmailVerificationChallenge.Issue(
            Guid.NewGuid(),
            Email,
            "hash",
            issuedAt,
            TimeSpan.FromMinutes(5));

    private static PlatformDbContext CreateContext(string database) =>
        new(
            new DbContextOptionsBuilder<PlatformDbContext>()
                .UseInMemoryDatabase(database)
                .Options);
}
