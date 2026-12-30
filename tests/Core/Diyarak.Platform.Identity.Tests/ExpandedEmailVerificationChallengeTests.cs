using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedEmailVerificationChallengeTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
    private static readonly EmailAddress Email = EmailAddress.Create("u963912345678@example.test");

    private static EmailVerificationChallenge CreateChallenge(TimeSpan? lifetime = null) =>
        EmailVerificationChallenge.Issue(
            Guid.NewGuid(), Email, "hash", Now, lifetime ?? TimeSpan.FromMinutes(5));

    [Fact]
    public void MaximumFailedAttempts_is_positive()
    {
        Assert.True(EmailVerificationChallenge.MaximumFailedAttempts > 0);
    }

    [Fact]
    public void IsOpen_false_at_exact_expiry()
    {
        EmailVerificationChallenge challenge = CreateChallenge();
        Assert.False(challenge.IsOpen(challenge.ExpiresAt));
    }

    [Fact]
    public void IsOpen_true_just_before_expiry()
    {
        EmailVerificationChallenge challenge = CreateChallenge();
        Assert.True(challenge.IsOpen(challenge.ExpiresAt.AddTicks(-1)));
    }

    [Fact]
    public void Correct_code_after_failed_attempts_still_verifies()
    {
        EmailVerificationChallenge challenge = CreateChallenge();
        challenge.Attempt(codeMatches: false, Now);
        challenge.Attempt(codeMatches: false, Now);

        Assert.Equal(EmailVerificationOutcome.Verified, challenge.Attempt(codeMatches: true, Now.AddMinutes(1)));
        Assert.NotNull(challenge.ConsumedAt);
    }

    [Fact]
    public void Issue_rejects_null_email()
    {
        Assert.Throws<ArgumentNullException>(() =>
            EmailVerificationChallenge.Issue(Guid.NewGuid(), null!, "hash", Now, TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void Issue_rejects_negative_lifetime()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EmailVerificationChallenge.Issue(Guid.NewGuid(), Email, "hash", Now, TimeSpan.FromMinutes(-1)));
    }

    [Fact]
    public void Restore_roundtrip_preserves_state()
    {
        EmailVerificationChallenge restored = EmailVerificationChallenge.Restore(
            Guid.NewGuid(), Email, "hash", Now, Now.AddMinutes(5), 2, Now.AddMinutes(3));

        Assert.Equal(2, restored.FailedAttempts);
        Assert.Equal(Now.AddMinutes(3), restored.ConsumedAt);
        Assert.False(restored.IsOpen(Now.AddMinutes(3)));
    }

    [Fact]
    public void Restore_rejects_negative_failed_attempts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            EmailVerificationChallenge.Restore(
                Guid.NewGuid(), Email, "hash", Now, Now.AddMinutes(5), -1, null));
    }

    [Fact]
    public void Email_number_is_preserved()
    {
        EmailVerificationChallenge challenge = CreateChallenge();
        Assert.Equal(Email, challenge.Email);
    }
}
