using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedUserSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IdleLifetime_is_30_days() => Assert.Equal(TimeSpan.FromDays(30), UserSession.IdleLifetime);

    [Fact]
    public void AbsoluteLifetime_is_90_days() => Assert.Equal(TimeSpan.FromDays(90), UserSession.AbsoluteLifetime);

    [Fact]
    public void RotationGracePeriod_is_30_seconds() => Assert.Equal(TimeSpan.FromSeconds(30), UserSession.RotationGracePeriod);

    [Fact]
    public void Start_sets_all_fields()
    {
        Guid id = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        UserSession session = UserSession.Start(id, userId, "h1", Now);

        Assert.Equal(id, session.Id);
        Assert.Equal(userId, session.UserId);
        Assert.Equal("h1", session.CurrentTokenHash);
        Assert.Null(session.PreviousTokenHash);
        Assert.Equal(Now, session.CreatedAt);
        Assert.Equal(Now, session.LastRotatedAt);
        Assert.Null(session.RevokedAt);
    }

    [Fact]
    public void Revoke_is_idempotent()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        session.Revoke(Now);
        DateTimeOffset first = session.RevokedAt!.Value;

        session.Revoke(Now.AddHours(1));
        Assert.Equal(first, session.RevokedAt);
    }

    [Fact]
    public void IsActive_false_at_exact_expiry()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        Assert.False(session.IsActive(session.ExpiresAt));
    }

    [Fact]
    public void IsActive_true_just_before_expiry()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        Assert.True(session.IsActive(session.ExpiresAt.AddTicks(-1)));
    }

    [Fact]
    public void Refresh_rejects_whitespace_new_token_hash()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        Assert.Throws<ArgumentException>(() => session.Refresh(true, false, false, " ", Now));
    }

    [Fact]
    public void Restore_roundtrip_preserves_all_fields()
    {
        Guid id = Guid.NewGuid();
        Guid userId = Guid.NewGuid();
        DateTimeOffset created = Now;
        DateTimeOffset rotated = Now.AddDays(5);
        DateTimeOffset expires = Now.AddDays(30);
        DateTimeOffset revoked = Now.AddDays(10);

        UserSession session = UserSession.Restore(id, userId, "current", "previous", "replaced", created, rotated, expires, revoked);

        Assert.Equal(id, session.Id);
        Assert.Equal(userId, session.UserId);
        Assert.Equal("current", session.CurrentTokenHash);
        Assert.Equal("previous", session.PreviousTokenHash);
        Assert.Equal("replaced", session.ReplacedTokenHash);
        Assert.Equal(created, session.CreatedAt);
        Assert.Equal(rotated, session.LastRotatedAt);
        Assert.Equal(expires, session.ExpiresAt);
        Assert.Equal(revoked, session.RevokedAt);
    }

    [Fact]
    public void Stale_outcome_does_not_rotate_token()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        session.Refresh(true, false, false, "h2", Now);

        UserSessionRefreshOutcome outcome = session.Refresh(false, true, false, "h3", Now.AddSeconds(10));

        Assert.Equal(UserSessionRefreshOutcome.Stale, outcome);
        Assert.Equal("h2", session.CurrentTokenHash);
    }

    [Fact]
    public void Refresh_at_exact_grace_boundary_is_still_stale()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        session.Refresh(true, false, false, "h2", Now);

        DateTimeOffset atBoundary = Now + UserSession.RotationGracePeriod;
        Assert.Equal(UserSessionRefreshOutcome.Stale, session.Refresh(false, true, false, "h3", atBoundary));
    }

    [Fact]
    public void The_previous_token_works_until_exactly_a_day_after_the_rotation()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        session.Refresh(true, false, false, "h2", Now);

        UserSession late = UserSession.Restore(session.Id, session.UserId, "h2", "h1", null, Now, Now, session.ExpiresAt, null);
        DateTimeOffset end = Now + UserSession.LostAnswerPeriod;

        Assert.Equal(TimeSpan.FromDays(1), UserSession.LostAnswerPeriod);
        Assert.Equal(UserSessionRefreshOutcome.Refreshed, session.Refresh(false, true, false, "h3", end));
        Assert.Equal(UserSessionRefreshOutcome.ReuseDetected, late.Refresh(false, true, false, "h3", end + TimeSpan.FromTicks(1)));
    }
}
