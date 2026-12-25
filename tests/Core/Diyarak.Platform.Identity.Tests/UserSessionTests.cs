using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class UserSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Start_sets_idle_expiry()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);

        Assert.Equal(Now + UserSession.IdleLifetime, session.ExpiresAt);
        Assert.True(session.IsActive(Now));
    }

    [Fact]
    public void Refresh_with_current_token_rotates_and_slides_expiry()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        DateTimeOffset later = Now.AddDays(10);

        Assert.Equal(UserSessionRefreshOutcome.Refreshed, session.Refresh(true, false, false, "h2", later));
        Assert.Equal("h2", session.CurrentTokenHash);
        Assert.Equal("h1", session.PreviousTokenHash);
        Assert.Equal(later + UserSession.IdleLifetime, session.ExpiresAt);
    }

    [Fact]
    public void Expiry_never_exceeds_absolute_lifetime()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        DateTimeOffset nearEnd = Now + UserSession.AbsoluteLifetime - TimeSpan.FromDays(1);

        // Keep the session alive by refreshing every 20 days until close to the absolute limit.
        for (DateTimeOffset at = Now.AddDays(20); at < nearEnd; at = at.AddDays(20))
            session.Refresh(true, false, false, $"h{at.Ticks}", at);
        session.Refresh(true, false, false, "final", nearEnd);

        Assert.Equal(Now + UserSession.AbsoluteLifetime, session.ExpiresAt);
        Assert.Equal(UserSessionRefreshOutcome.Invalid, session.Refresh(true, false, false, "x", Now + UserSession.AbsoluteLifetime));
    }

    [Fact]
    public void Previous_token_within_grace_is_stale_and_after_a_day_revokes()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        session.Refresh(true, false, false, "h2", Now);

        Assert.Equal(UserSessionRefreshOutcome.Stale, session.Refresh(false, true, false, "h3", Now.AddSeconds(10)));
        Assert.True(session.IsActive(Now.AddSeconds(10)));

        Assert.Equal(UserSessionRefreshOutcome.ReuseDetected, session.Refresh(false, true, false, "h3", Now.AddDays(2)));
        Assert.False(session.IsActive(Now.AddDays(2)));
        Assert.Equal(UserSessionRefreshOutcome.Invalid, session.Refresh(true, false, false, "h4", Now.AddDays(2)));
    }

    [Fact]
    public void Previous_token_gets_a_new_one_when_the_answer_was_lost_even_twice()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        session.Refresh(true, false, false, "h2", Now);

        DateTimeOffset later = Now.AddMinutes(5);
        Assert.Equal(UserSessionRefreshOutcome.Refreshed, session.Refresh(false, true, false, "h3", later));
        Assert.Equal(("h3", "h1", "h2"), (session.CurrentTokenHash, session.PreviousTokenHash, session.ReplacedTokenHash));
        Assert.Equal((later, later + UserSession.IdleLifetime), (session.LastRotatedAt, session.ExpiresAt));

        Assert.Equal(UserSessionRefreshOutcome.Stale, session.Refresh(false, true, false, "h4", later.AddSeconds(5)));
        Assert.Equal(UserSessionRefreshOutcome.Refreshed, session.Refresh(false, true, false, "h4", later.AddMinutes(1)));
        Assert.Equal(("h4", "h1", "h3"), (session.CurrentTokenHash, session.PreviousTokenHash, session.ReplacedTokenHash));
    }

    [Fact]
    public void A_token_given_up_as_lost_revokes_the_session_when_someone_holds_it_after_all()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        session.Refresh(true, false, false, "h2", Now);
        session.Refresh(false, true, false, "h3", Now.AddMinutes(1));

        Assert.Equal(UserSessionRefreshOutcome.Stale, session.Refresh(false, false, true, "h4", Now.AddMinutes(1)));

        // Still so after the session went on.
        session.Refresh(true, false, false, "h4", Now.AddMinutes(10));
        Assert.Equal("h2", session.ReplacedTokenHash);
        Assert.Equal(UserSessionRefreshOutcome.ReuseDetected, session.Refresh(false, false, true, "h5", Now.AddMinutes(20)));
        Assert.False(session.IsActive(Now.AddMinutes(20)));
    }

    [Fact]
    public void Unknown_token_expired_or_revoked_session_is_invalid()
    {
        UserSession session = UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), "h1", Now);
        Assert.Equal(UserSessionRefreshOutcome.Invalid, session.Refresh(false, false, false, "h2", Now));
        Assert.Equal(UserSessionRefreshOutcome.Invalid, session.Refresh(true, false, false, "h2", Now + UserSession.IdleLifetime));

        session.Revoke(Now);
        Assert.Equal(UserSessionRefreshOutcome.Invalid, session.Refresh(true, false, false, "h2", Now));
    }

    [Fact]
    public void Start_rejects_empty_identifiers()
    {
        Assert.Throws<ArgumentException>(() => UserSession.Start(Guid.Empty, Guid.NewGuid(), "h", Now));
        Assert.Throws<ArgumentException>(() => UserSession.Start(Guid.NewGuid(), Guid.Empty, "h", Now));
        Assert.Throws<ArgumentException>(() => UserSession.Start(Guid.NewGuid(), Guid.NewGuid(), " ", Now));
    }
}
