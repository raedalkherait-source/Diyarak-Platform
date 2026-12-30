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
        Assert.True(PurgeStaleSignInDataUseCase.ChallengeRetention > RequestEmailVerificationUseCase.CodeLifetime);
        Assert.True(PurgeStaleSignInDataUseCase.ChallengeRetention > RequestEmailVerificationUseCase.ThrottleWindow);
    }

    [Fact]
    public async Task A_code_is_deleted_a_day_after_it_was_requested()
    {
        Assert.True((await RequestCodeAsync("u963912345678@example.test")).IsSuccess);
        _clock.Advance(PurgeStaleSignInDataUseCase.ChallengeRetention - TimeSpan.FromMinutes(1));
        Assert.True((await RequestCodeAsync("u963923456789@example.test")).IsSuccess);

        Assert.Equal(new SignInDataPurge(0, 0), await PurgeAsync());
        Assert.Equal(2, _store.Challenges.Count);

        _clock.Advance(TimeSpan.FromMinutes(2));

        Assert.Equal(new SignInDataPurge(1, 0), await PurgeAsync());
        EmailVerificationChallenge kept = Assert.Single(_store.Challenges.Values);
        Assert.Equal("u963923456789@example.test", kept.Email.Value);
    }

    [Fact]
    public async Task Purging_does_not_lift_the_request_limit()
    {
        for (int request = 0; request < RequestEmailVerificationUseCase.MaximumCodesPerWindow; request++)
            Assert.True((await RequestCodeAsync("u963912345678@example.test")).IsSuccess);

        await PurgeAsync();

        Assert.Equal(EmailAuthenticationErrors.TooManyRequests, (await RequestCodeAsync("u963912345678@example.test")).Error);
    }

    [Fact]
    public async Task Sessions_are_deleted_a_day_after_they_were_signed_out_or_expired()
    {
        EmailSignInResult active = await SignInAsync("u963912345678@example.test");
        EmailSignInResult signedOut = await SignInAsync("u963923456789@example.test");
        EmailSignInResult idle = await SignInAsync("u963934567890@example.test");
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
        EmailAddress email = EmailAddress.Create("u963912345678@example.test");
        DateTimeOffset issuedAt = _clock.GetUtcNow() - TimeSpan.FromDays(2);
        for (int index = 0; index < stale; index++)
        {
            var challenge = EmailVerificationChallenge.Issue(Guid.NewGuid(), email, "hash", issuedAt, RequestEmailVerificationUseCase.CodeLifetime);
            _store.Challenges[challenge.Id] = challenge;
        }

        Assert.Equal(new SignInDataPurge(stale, 0), await PurgeAsync());
        Assert.Empty(_store.Challenges);
        Assert.Equal(challengeBatches.Append(0), _store.RetentionBatches);
    }

    private Task<SignInDataPurge> PurgeAsync() =>
        new PurgeStaleSignInDataUseCase(_store, _clock).ExecuteAsync();

    private Task<Result<DateTimeOffset>> RequestCodeAsync(string email) =>
        new RequestEmailVerificationUseCase(_store, _store, _store, _sender, _clock, new SignInCodeBudget()).ExecuteAsync(email);

    private Task<Result<RefreshedSession>> RefreshAsync(string token) =>
        new RefreshSessionUseCase(_store, _store, _issuer, _clock).ExecuteAsync(token);

    private async Task<EmailSignInResult> SignInAsync(string email)
    {
        Assert.True((await RequestCodeAsync(email)).IsSuccess);
        Result<EmailSignInResult> result =
            await new VerifyEmailUseCase(_store, _store, _store, _issuer, _clock, _store).ExecuteAsync(email, _sender.Sent[^1].Code);
        Assert.True(result.IsSuccess);
        return result.Value;
    }

    private static Guid SessionId(EmailSignInResult signIn) =>
        Guid.ParseExact(signIn.RefreshToken!.Value.Split('.')[0], "N");
}
