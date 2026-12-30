using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class MySessionsTests
{
    private const string Email = "u963912345678@example.test";
    private const string AndroidChrome = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";
    private const string WindowsEdge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0";

    private readonly InMemoryIdentityStore _store = new();
    private readonly CapturingOtpSender _sender = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenIssuer _issuer = new();

    [Fact]
    public async Task Each_sign_in_records_its_device_and_tokens_name_their_session()
    {
        EmailSignInResult email = await SignInAsync(AndroidChrome);
        EmailSignInResult laptop = await SignInAsync(null);

        UserSession onEmail = _store.Sessions[SessionId(email)];
        Assert.Equal(new SessionDevice(SessionBrowser.Chrome, SessionPlatform.Android), onEmail.Device);
        Assert.Null(_store.Sessions[SessionId(laptop)].Device);

        Result<RefreshedSession> refreshed = await RefreshAsync(email.RefreshToken!.Value);
        Assert.True(refreshed.IsSuccess);
        Assert.Equal(new Guid?[] { SessionId(email), SessionId(laptop), SessionId(email) }, _issuer.SessionIds);
    }

    [Fact]
    public async Task The_list_shows_active_sessions_most_recently_used_first_and_marks_the_current_one()
    {
        DateTimeOffset emailSignedInAt = _clock.GetUtcNow();
        EmailSignInResult email = await SignInAsync(AndroidChrome);
        _clock.Advance(TimeSpan.FromHours(1));
        EmailSignInResult laptop = await SignInAsync(WindowsEdge);
        _clock.Advance(TimeSpan.FromHours(1));
        EmailSignInResult signedOut = await SignInAsync(WindowsEdge);
        await new RevokeSessionUseCase(_store, _store, _clock).ExecuteAsync(signedOut.RefreshToken!.Value);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.True((await RefreshAsync(email.RefreshToken!.Value)).IsSuccess);

        IReadOnlyList<MySession> sessions = await ListAsync(email.UserId, current: SessionId(laptop));

        Assert.Equal(new[] { SessionId(email), SessionId(laptop) }, sessions.Select(session => session.Id));
        MySession first = sessions[0];
        Assert.Equal(new SessionDevice(SessionBrowser.Chrome, SessionPlatform.Android), first.Device);
        Assert.Equal(emailSignedInAt, first.SignedInAt);
        Assert.Equal(_clock.GetUtcNow(), first.LastUsedAt);
        Assert.False(first.IsCurrent);
        Assert.True(sessions[1].IsCurrent);

        Assert.Empty(await ListAsync(Guid.NewGuid(), current: null));
    }

    [Fact]
    public async Task Expired_sessions_are_not_listed()
    {
        EmailSignInResult idle = await SignInAsync(AndroidChrome);
        _clock.Advance(UserSession.IdleLifetime);

        Assert.Empty(await ListAsync(idle.UserId, current: null));
    }

    [Fact]
    public async Task Signing_out_another_device_ends_only_that_session()
    {
        EmailSignInResult email = await SignInAsync(AndroidChrome);
        EmailSignInResult laptop = await SignInAsync(WindowsEdge);

        Result result = await RevokeAsync(email.UserId, SessionId(laptop));

        Assert.True(result.IsSuccess);
        Assert.Equal(SessionId(email), Assert.Single(await ListAsync(email.UserId, current: SessionId(email))).Id);
        Assert.Equal(SessionErrors.Invalid, (await RefreshAsync(laptop.RefreshToken!.Value)).Error);
        Assert.True((await RefreshAsync(email.RefreshToken!.Value)).IsSuccess);

        Assert.Equal(SessionErrors.NotFound, (await RevokeAsync(email.UserId, SessionId(laptop))).Error);
    }

    [Fact]
    public async Task Another_users_session_or_an_unknown_one_is_not_found_and_left_alone()
    {
        EmailSignInResult signIn = await SignInAsync(AndroidChrome);

        Assert.Equal(SessionErrors.NotFound, (await RevokeAsync(Guid.NewGuid(), SessionId(signIn))).Error);
        Assert.Equal(SessionErrors.NotFound, (await RevokeAsync(signIn.UserId, Guid.NewGuid())).Error);
        Assert.True(_store.Sessions[SessionId(signIn)].IsActive(_clock.GetUtcNow()));
    }

    [Fact]
    public async Task A_sign_out_that_loses_a_race_with_a_renewal_asks_to_try_again()
    {
        EmailSignInResult email = await SignInAsync(AndroidChrome);
        EmailSignInResult laptop = await SignInAsync(WindowsEdge);
        _store.FailNextSave = true;

        Assert.Equal(SessionErrors.Stale, (await RevokeAsync(email.UserId, SessionId(laptop))).Error);
        Assert.True(_store.Sessions[SessionId(laptop)].IsActive(_clock.GetUtcNow()));
    }

    private Task<IReadOnlyList<MySession>> ListAsync(Guid userId, Guid? current) =>
        new ListMySessionsUseCase(_store, _clock).ExecuteAsync(userId, current);

    private Task<Result> RevokeAsync(Guid userId, Guid sessionId) =>
        new RevokeMySessionUseCase(_store, _store, _clock).ExecuteAsync(userId, sessionId);

    private Task<Result<RefreshedSession>> RefreshAsync(string token) =>
        new RefreshSessionUseCase(_store, _store, _issuer, _clock).ExecuteAsync(token);

    private async Task<EmailSignInResult> SignInAsync(string? userAgent)
    {
        Assert.True((await new RequestEmailVerificationUseCase(_store, _store, _store, _sender, _clock, new SignInCodeBudget()).ExecuteAsync(Email)).IsSuccess);
        Result<EmailSignInResult> result = await new VerifyEmailUseCase(_store, _store, _store, _issuer, _clock, _store)
            .ExecuteAsync(Email, _sender.Sent[^1].Code, userAgent);
        Assert.True(result.IsSuccess);
        _clock.Advance(TimeSpan.FromMinutes(6));
        return result.Value;
    }

    private static Guid SessionId(EmailSignInResult signIn) =>
        Guid.ParseExact(signIn.RefreshToken!.Value.Split('.')[0], "N");
}
