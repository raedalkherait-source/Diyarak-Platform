using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class SignInDataRetentionTests
{
    private readonly InMemoryIdentityStore _store = new();
    private readonly CapturingOtpSender _sender = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenIssuer _issuer = new();

    [Fact]
    public void Codes_outlive_their_use_and_the_request_limit()
    {
        Assert.True(PurgeStaleSignInDataUseCase.ChallengeRetention > RequestPhoneVerificationUseCase.CodeLifetime);
        Assert.True(PurgeStaleSignInDataUseCase.ChallengeRetention > RequestPhoneVerificationUseCase.ThrottleWindow);
    }

    [Fact]
    public async Task A_code_is_deleted_a_day_after_it_was_requested()
    {
        Assert.True((await RequestCodeAsync("+963912345678")).IsSuccess);
        _clock.Advance(PurgeStaleSignInDataUseCase.ChallengeRetention - TimeSpan.FromMinutes(1));
        Assert.True((await RequestCodeAsync("+963923456789")).IsSuccess);

        Assert.Equal(new SignInDataPurge(0, 0), await PurgeAsync());
        Assert.Equal(2, _store.Challenges.Count);

        _clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(new SignInDataPurge(1, 0), await PurgeAsync());
        PhoneVerificationChallenge kept = Assert.Single(_store.Challenges.Values);
        Assert.Equal("+963923456789", kept.PhoneNumber.Value);
    }

    [Fact]
    public async Task Purging_does_not_lift_the_request_limit()
    {
        for (int request = 0; request < RequestPhoneVerificationUseCase.MaximumCodesPerWindow; request++)
            Assert.True((await RequestCodeAsync("+963912345678")).IsSuccess);

        await PurgeAsync();

        Assert.Equal(PhoneAuthenticationErrors.TooManyRequests, (await RequestCodeAsync("+963912345678")).Error);
    }

    [Fact]
    public async Task Sessions_are_deleted_a_day_after_they_were_signed_out_or_expired()
    {
        PhoneSignInResult active = await SignInAsync("+963912345678");
        PhoneSignInResult signedOut = await SignInAsync("+963923456789");
        PhoneSignInResult idle = await SignInAsync("+963934567890");
        await new RevokeSessionUseCase(_store, _store, _clock).ExecuteAsync(signedOut.RefreshToken!.Value);

        _clock.Advance(PurgeStaleSignInDataUseCase.EndedSessionRetention - TimeSpan.FromMinutes(1));
        Assert.Equal(new SignInDataPurge(0, 0), await PurgeAsync());

        _clock.Advance(TimeSpan.FromMinutes(2));
        // The three sign-in codes go too, a day after they were requested.
        Assert.Equal(new SignInDataPurge(3, 1), await PurgeAsync());
        Assert.False(_store.Sessions.ContainsKey(SessionId(signedOut)));
        Assert.Equal(SessionErrors.Invalid, (await RefreshAsync(signedOut.RefreshToken!.Value)).Error);

        // The active device keeps refreshing; the idle one expires and is deleted a day later.
        _clock.Advance(TimeSpan.FromDays(20));
        Result<RefreshedSession> refreshed = await RefreshAsync(active.RefreshToken!.Value);
        Assert.True(refreshed.IsSuccess);
        _clock.Advance(UserSession.IdleLifetime - TimeSpan.FromDays(21) + PurgeStaleSignInDataUseCase.EndedSessionRetention + TimeSpan.FromMinutes(1));

        Assert.Equal(new SignInDataPurge(0, 1), await PurgeAsync());
        Assert.Equal(SessionId(active), Assert.Single(_store.Sessions.Keys));
        Assert.Equal(SessionErrors.Invalid, (await RefreshAsync(idle.RefreshToken!.Value)).Error);
        Assert.True((await RefreshAsync(refreshed.Value.RefreshToken.Value)).IsSuccess);
    }

    [Theory]
    [InlineData(0, new[] { 0 })]
    [InlineData(999, new[] { 999 })]
    [InlineData(1_000, new[] { 1_000, 0 })]
    [InlineData(2_500, new[] { 1_000, 1_000, 500 })]
    public async Task A_backlog_is_deleted_in_batches(int stale, int[] challengeBatches)
    {
        PhoneNumber phone = PhoneNumber.Create("+963912345678");
        DateTimeOffset issuedAt = _clock.GetUtcNow() - TimeSpan.FromDays(2);
        for (int index = 0; index < stale; index++)
        {
            var challenge = PhoneVerificationChallenge.Issue(Guid.NewGuid(), phone, "hash", issuedAt, RequestPhoneVerificationUseCase.CodeLifetime);
            _store.Challenges[challenge.Id] = challenge;
        }

        Assert.Equal(new SignInDataPurge(stale, 0), await PurgeAsync());
        Assert.Empty(_store.Challenges);
        Assert.Equal(challengeBatches.Append(0), _store.RetentionBatches);
    }

    private Task<SignInDataPurge> PurgeAsync() =>
        new PurgeStaleSignInDataUseCase(_store, _clock).ExecuteAsync();

    private Task<Result<DateTimeOffset>> RequestCodeAsync(string phone) =>
        new RequestPhoneVerificationUseCase(_store, _store, _store, _sender, _clock, new SignInCodeBudget()).ExecuteAsync(phone);

    private Task<Result<RefreshedSession>> RefreshAsync(string token) =>
        new RefreshSessionUseCase(_store, _store, _issuer, _clock).ExecuteAsync(token);

    private async Task<PhoneSignInResult> SignInAsync(string phone)
    {
        Assert.True((await RequestCodeAsync(phone)).IsSuccess);
        Result<PhoneSignInResult> result =
            await new VerifyPhoneUseCase(_store, _store, _store, _issuer, _clock, _store).ExecuteAsync(phone, _sender.Sent[^1].Code);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static Guid SessionId(PhoneSignInResult signIn) =>
        Guid.ParseExact(signIn.RefreshToken!.Value.Split('.')[0], "N");
}
