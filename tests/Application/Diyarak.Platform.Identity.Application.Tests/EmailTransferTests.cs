using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

/// <summary>Signing in with the number that an administrator lets an account go to (ADR-0270).</summary>
public sealed class EmailTransferTests
{
    private const string Old = "u963912345678@example.test";
    private const string New = "u963933222111@example.test";

    private readonly InMemoryIdentityStore _store = new();
    private readonly CapturingOtpSender _sender = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenIssuer _issuer = new();

    [Fact]
    public async Task The_new_number_opens_the_account_after_a_week_and_not_before()
    {
        Guid user = (await SignInAsync(Old)).Value.UserId;
        Start(user);

        // Signing up early would take the number that the account waits for.
        _clock.Advance(EmailTransfer.WaitingPeriod - TimeSpan.FromHours(1));
        Assert.Equal(EmailAuthenticationErrors.TransferWaiting, (await SignInAsync(New)).Error);
        Assert.False(_store.Accounts.ContainsKey(New));

        _clock.Advance(TimeSpan.FromHours(1));
        EmailSignInResult opened = (await SignInAsync(New)).Value;
        Assert.Equal((user, false), (opened.UserId, opened.IsNewUser));
        Assert.Equal(user, _store.Accounts[New].UserId);
        Assert.False(_store.Accounts.ContainsKey(Old));
        Assert.Empty(_store.Transfers);

        // Only the device that signed in now is left, and the old number is anybody's.
        Assert.Single(_store.Sessions.Values, session => session.RevokedAt is null);
        Assert.True((await SignInAsync(Old)).Value.IsNewUser);
    }

    [Fact]
    public async Task Whoever_signs_in_or_uses_a_device_keeps_the_account()
    {
        EmailSignInResult signedIn = (await SignInAsync(Old)).Value;
        Start(signedIn.UserId);
        Assert.True((await new RefreshSessionUseCase(_store, _store, _issuer, _clock, _store).ExecuteAsync(signedIn.RefreshToken!.Value)).IsSuccess);
        Assert.Empty(_store.Transfers);

        Start(signedIn.UserId);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True((await SignInAsync(Old)).IsSuccess);
        Assert.Empty(_store.Transfers);

        _clock.Advance(EmailTransfer.WaitingPeriod);
        Assert.NotEqual(signedIn.UserId, (await SignInAsync(New)).Value.UserId);
    }

    [Fact]
    public async Task Another_code_or_a_stopped_transfer_opens_nothing()
    {
        Guid user = (await SignInAsync(Old)).Value.UserId;
        Start(user);
        _clock.Advance(EmailTransfer.WaitingPeriod);

        await Request().ExecuteAsync(New);
        string wrong = _sender.Sent[^1].Code == "111111" ? "222222" : "111111";
        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, (await Verify().ExecuteAsync(New, wrong)).Error);

        // The administrator stops it at the same moment, so that the commit fails.
        _store.FailNextSave = true;
        Assert.Equal(EmailAuthenticationErrors.ConcurrentModification, (await Verify().ExecuteAsync(New, _sender.Sent[^1].Code)).Error);
        Assert.Equal(user, _store.Accounts[Old].UserId);
    }

    [Fact]
    public async Task A_transfer_that_nobody_used_for_a_month_is_over_and_deleted()
    {
        Guid user = (await SignInAsync(Old)).Value.UserId;
        Start(user);
        _clock.Advance(EmailTransfer.Lifetime);

        Assert.True((await SignInAsync(New)).Value.IsNewUser);
        Assert.Equal(user, _store.Accounts[Old].UserId);
        _clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(1, (await new PurgeStaleSignInDataUseCase(_store, _clock).ExecuteAsync()).Transfers);
    }

    private void Start(Guid user) => _store.Transfers[user] = new EmailTransfer(user, EmailAddress.Create(New), _clock.GetUtcNow());

    private async Task<Result<EmailSignInResult>> SignInAsync(string email)
    {
        Assert.True((await Request().ExecuteAsync(email)).IsSuccess);
        return await Verify().ExecuteAsync(email, _sender.Sent[^1].Code);
    }

    private RequestEmailVerificationUseCase Request() => new(_store, _store, _store, _sender, _clock, new SignInCodeBudget());

    private VerifyEmailUseCase Verify() => new(_store, _store, _store, _issuer, _clock, _store, _store);
}
