using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class EmailVerificationChallengeTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);

    private static readonly EmailAddress Email =
        EmailAddress.Create("u963912345678@example.test");

    [Fact]
    public void Issue_sets_expiry_from_lifetime_and_starts_open()
    {
        EmailVerificationChallenge challenge = CreateChallenge();

        Assert.Equal(Now.AddMinutes(5), challenge.ExpiresAt);
        Assert.Equal(0, challenge.FailedAttempts);
        Assert.Null(challenge.ConsumedAt);
        Assert.True(challenge.IsOpen(Now));
    }

    [Fact]
    public void Matching_code_verifies_and_consumes_challenge()
    {
        EmailVerificationChallenge challenge = CreateChallenge();

        EmailVerificationOutcome outcome =
            challenge.Attempt(codeMatches: true, Now.AddMinutes(1));

        Assert.Equal(EmailVerificationOutcome.Verified, outcome);
        Assert.Equal(Now.AddMinutes(1), challenge.ConsumedAt);
        Assert.False(challenge.IsOpen(Now.AddMinutes(1)));
    }

    [Fact]
    public void Consumed_challenge_cannot_be_reused()
    {
        EmailVerificationChallenge challenge = CreateChallenge();
        challenge.Attempt(codeMatches: true, Now);

        Assert.Equal(
            EmailVerificationOutcome.AlreadyUsed,
            challenge.Attempt(codeMatches: true, Now));
    }

    [Fact]
    public void Expired_challenge_rejects_even_matching_code()
    {
        EmailVerificationChallenge challenge = CreateChallenge();

        Assert.Equal(
            EmailVerificationOutcome.Expired,
            challenge.Attempt(codeMatches: true, Now.AddMinutes(5)));
        Assert.Null(challenge.ConsumedAt);
    }

    [Fact]
    public void Wrong_codes_lock_challenge_after_maximum_attempts()
    {
        EmailVerificationChallenge challenge = CreateChallenge();

        for (int i = 1; i < EmailVerificationChallenge.MaximumFailedAttempts; i++)
        {
            Assert.Equal(
                EmailVerificationOutcome.InvalidCode,
                challenge.Attempt(codeMatches: false, Now));
        }

        Assert.Equal(
            EmailVerificationOutcome.TooManyAttempts,
            challenge.Attempt(codeMatches: false, Now));
        Assert.Equal(
            EmailVerificationOutcome.TooManyAttempts,
            challenge.Attempt(codeMatches: true, Now));
        Assert.Null(challenge.ConsumedAt);
    }

    [Fact]
    public void Issue_rejects_empty_identifier_and_non_positive_lifetime()
    {
        Assert.Throws<ArgumentException>(
            () => EmailVerificationChallenge.Issue(Guid.Empty, Email, "hash", Now, TimeSpan.FromMinutes(5)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => EmailVerificationChallenge.Issue(Guid.NewGuid(), Email, "hash", Now, TimeSpan.Zero));
        Assert.Throws<ArgumentException>(
            () => EmailVerificationChallenge.Issue(Guid.NewGuid(), Email, " ", Now, TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Restore_rejects_failed_attempts_above_maximum()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => EmailVerificationChallenge.Restore(
                Guid.NewGuid(),
                Email,
                "hash",
                Now,
                Now.AddMinutes(5),
                EmailVerificationChallenge.MaximumFailedAttempts + 1,
                consumedAt: null));
    }

    [Fact]
    public void Email_account_rejects_empty_user()
    {
        Assert.Throws<ArgumentException>(
            () => new EmailAccount(Email, Guid.Empty, Now));
    }

    private static EmailVerificationChallenge CreateChallenge() =>
        EmailVerificationChallenge.Issue(
            Guid.NewGuid(),
            Email,
            "hash",
            Now,
            TimeSpan.FromMinutes(5));
}
