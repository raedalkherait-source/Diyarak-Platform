using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class MySessionsTests
{
    private const string Phone = "+963912345678";
    private const string AndroidChrome = "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Mobile Safari/537.36";
    private const string WindowsEdge = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Edg/131.0.0.0";

    private readonly InMemoryIdentityStore _store = new();
    private readonly CapturingOtpSender _sender = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenIssuer _issuer = new();

    [Fact]
    public async Task Each_sign_in_records_its_device_and_tokens_name_their_session()
    {
        PhoneSignInResult phone = await SignInAsync(AndroidChrome);
        PhoneSignInResult laptop = await SignInAsync(null);

        UserSession onPhone = _store.Sessions[SessionId(phone)];
        Assert.Equal(new SessionDevice(SessionBrowser.Chrome, SessionPlatform.Android), onPhone.Device);
        Assert.Null(_store.Sessions[SessionId(laptop)].Device);

        Result<RefreshedSession> refreshed = await RefreshAsync(phone.RefreshToken!.Value);
        Assert.True(refreshed.IsSuccess);
        Assert.Equal(new Guid?[] { SessionId(phone), SessionId(laptop), SessionId(phone) }, _issuer.SessionIds);
    }

    [Fact]
    public async Task The_list_shows_active_sessions_most_recently_used_first_and_marks_the_current_one()
    {
        DateTimeOffset phoneSignedInAt = _clock.GetUtcNow();
        PhoneSignInResult phone = await SignInAsync(AndroidChrome);
        _clock.Advance(TimeSpan.FromHours(1));
        PhoneSignInResult laptop = await SignInAsync(WindowsEdge);
        _clock.Advance(TimeSpan.FromHours(1));
        PhoneSignInResult signedOut = await SignInAsync(WindowsEdge);
        await new RevokeSessionUseCase(_store, _store, _clock).ExecuteAsync(signedOut.RefreshToken!.Value);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.True((await RefreshAsync(phone.RefreshToken!.Value)).IsSuccess);

        IReadOnlyList<MySession> sessions = await ListAsync(phone.UserId, current: SessionId(laptop));

        Assert.Equal(new[] { SessionId(phone), SessionId(laptop) }, sessions.Select(session => session.Id));
        MySession first = sessions[0];
        Assert.Equal(new SessionDevice(SessionBrowser.Chrome, SessionPlatform.Android), first.Device);
        Assert.Equal(phoneSignedInAt, first.SignedInAt);
        Assert.Equal(_clock.GetUtcNow(), first.LastUsedAt);
        Assert.False(first.IsCurrent);
        Assert.True(sessions[1].IsCurrent);

        Assert.Empty(await ListAsync(Guid.NewGuid(), current: null));
    }

    [Fact]
    public async Task Expired_sessions_are_not_listed()
    {
        PhoneSignInResult idle = await SignInAsync(AndroidChrome);
        _clock.Advance(UserSession.IdleLifetime);

        Assert.Empty(await ListAsync(idle.UserId, current: null));
    }

    [Fact]
    public async Task Signing_out_another_device_ends_only_that_session()
    {
        PhoneSignInResult phone = await SignInAsync(AndroidChrome);
        PhoneSignInResult laptop = await SignInAsync(WindowsEdge);

        Result result = await RevokeAsync(phone.UserId, SessionId(laptop));

        Assert.True(result.IsSuccess);
        Assert.Equal(SessionId(phone), Assert.Single(await ListAsync(phone.UserId, current: SessionId(phone))).Id);
        Assert.Equal(SessionErrors.Invalid, (await RefreshAsync(laptop.RefreshToken!.Value)).Error);
        Assert.True((await RefreshAsync(phone.RefreshToken!.Value)).IsSuccess);

        Assert.Equal(SessionErrors.NotFound, (await RevokeAsync(phone.UserId, SessionId(laptop))).Error);
    }

    [Fact]
    public async Task Another_users_session_or_an_unknown_one_is_not_found_and_left_alone()
    {
        PhoneSignInResult signIn = await SignInAsync(AndroidChrome);

        Assert.Equal(SessionErrors.NotFound, (await RevokeAsync(Guid.NewGuid(), SessionId(signIn))).Error);
        Assert.Equal(SessionErrors.NotFound, (await RevokeAsync(signIn.UserId, Guid.NewGuid())).Error);
        Assert.True(_store.Sessions[SessionId(signIn)].IsActive(_clock.GetUtcNow()));
    }

    [Fact]
    public async Task A_sign_out_that_loses_a_race_with_a_renewal_asks_to_try_again()
    {
        PhoneSignInResult phone = await SignInAsync(AndroidChrome);
        PhoneSignInResult laptop = await SignInAsync(WindowsEdge);
        _store.FailNextSave = true;

        Assert.Equal(SessionErrors.Stale, (await RevokeAsync(phone.UserId, SessionId(laptop))).Error);
        Assert.True(_store.Sessions[SessionId(laptop)].IsActive(_clock.GetUtcNow()));
    }

    private Task<IReadOnlyList<MySession>> ListAsync(Guid userId, Guid? current) =>
        new ListMySessionsUseCase(_store, _clock).ExecuteAsync(userId, current);

    private Task<Result> RevokeAsync(Guid userId, Guid sessionId) =>
        new RevokeMySessionUseCase(_store, _store, _clock).ExecuteAsync(userId, sessionId);

    private Task<Result<RefreshedSession>> RefreshAsync(string token) =>
        new RefreshSessionUseCase(_store, _store, _issuer, _clock).ExecuteAsync(token);

    private async Task<PhoneSignInResult> SignInAsync(string? userAgent)
    {
        Assert.True((await new RequestPhoneVerificationUseCase(_store, _store, _store, _sender, _clock, new SignInCodeBudget()).ExecuteAsync(Phone)).IsSuccess);
        Result<PhoneSignInResult> result = await new VerifyPhoneUseCase(_store, _store, _store, _issuer, _clock, _store)
            .ExecuteAsync(Phone, _sender.Sent[^1].Code, userAgent);
        Assert.True(result.IsSuccess);
        _clock.Advance(TimeSpan.FromMinutes(6));
        return result.Value;
    }

    private static Guid SessionId(PhoneSignInResult signIn) =>
        Guid.ParseExact(signIn.RefreshToken!.Value.Split('.')[0], "N");
}
