using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

/// <summary>Moving an account to another email address (ADR-0269).</summary>
public sealed class ChangeEmailTests
{
    private const string Old = "u963912345678@example.test";
    private const string New = "u963933222111@example.test";

    private readonly InMemoryIdentityStore _store = new();
    private readonly CapturingOtpSender _sender = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 29, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenIssuer _issuer = new();
    private readonly Settings _settings = new();

    [Fact]
    public async Task The_account_moves_to_the_new_number_and_only_this_device_stays_signed_in()
    {
        (Guid user, Guid here) = await SignInAsync(Old);
        (_, Guid other) = await SignInAsync(Old);

        _store.Transfers[user] = new EmailTransfer(user, EmailAddress.Create("u963933222119@example.test"), _clock.GetUtcNow());
        Assert.True((await Send().ExecuteAsync(user, New)).IsSuccess);
        Assert.Equal(New, _sender.Sent[^1].Email.Value);
        Assert.True((await Change().ExecuteAsync(user, here, New, _sender.Sent[^1].Code)).IsSuccess);

        Assert.Equal(New, (await new GetMyEmailUseCase(_store).ExecuteAsync(user))?.Value);
        Assert.Null(_store.Sessions[here].RevokedAt);
        Assert.NotNull(_store.Sessions[other].RevokedAt);
        Assert.Equal([Old], _settings.Told);
        Assert.Empty(_store.Transfers);

        // The new number opens the account, and the old one a new account.
        Assert.Equal(user, (await SignInAsync(New)).User);
        Assert.NotEqual(user, (await SignInAsync(Old)).User);
    }

    [Fact]
    public async Task A_wrong_code_counts_and_changes_nothing()
    {
        (Guid user, Guid here) = await SignInAsync(Old);
        await Send().ExecuteAsync(user, New);
        string code = _sender.Sent[^1].Code;

        Result wrong = await Change().ExecuteAsync(user, here, New, code == "111111" ? "222222" : "111111");

        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, wrong.Error);
        Assert.Contains(_store.Challenges.Values, challenge => challenge.FailedAttempts == 1);
        Assert.True(_store.Accounts.ContainsKey(Old));
        Assert.Empty(_settings.Told);

        // The code of another number is not enough either.
        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, (await Change().ExecuteAsync(user, here, "u963933222112@example.test", code)).Error);
    }

    [Fact]
    public async Task Another_accounts_number_is_refused_once_it_is_proved()
    {
        (Guid user, Guid here) = await SignInAsync(Old);
        (Guid other, _) = await SignInAsync(New);
        _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.True((await Send().ExecuteAsync(user, New)).IsSuccess);
        string code = _sender.Sent[^1].Code;
        Assert.Equal(EmailAuthenticationErrors.EmailTaken, (await Change().ExecuteAsync(user, here, New, code)).Error);

        Assert.Equal(user, _store.Accounts[Old].UserId);
        Assert.Equal(other, _store.Accounts[New].UserId);
        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, (await Change().ExecuteAsync(user, here, New, code)).Error);
    }

    [Fact]
    public async Task The_same_address_an_administrators_and_an_account_without_one_are_refused_without_a_message()
    {
        (Guid user, _) = await SignInAsync(Old);
        int sent = _sender.Sent.Count;

        Assert.Equal(EmailAuthenticationErrors.InvalidEmail, (await Send().ExecuteAsync(user, "0933222111")).Error);
        Assert.Equal(EmailAuthenticationErrors.SameEmail, (await Send().ExecuteAsync(user, Old)).Error);
        Assert.Equal(EmailAuthenticationErrors.NoAccount, (await Send().ExecuteAsync(Guid.NewGuid(), New)).Error);
        _settings.Reserved = Old;
        Assert.Equal(EmailAuthenticationErrors.ReservedEmail, (await Send().ExecuteAsync(user, New)).Error);
        Assert.Equal(EmailAuthenticationErrors.ReservedEmail, (await Change().ExecuteAsync(user, null, New, "123456")).Error);
        Assert.Equal(sent, _sender.Sent.Count);
    }

    [Fact]
    public async Task A_conflict_changes_nothing_and_tells_nobody()
    {
        (Guid user, Guid here) = await SignInAsync(Old);
        await Send().ExecuteAsync(user, New);
        string code = _sender.Sent[^1].Code;

        _store.FailNextSave = true;
        Assert.Equal(EmailAuthenticationErrors.ConcurrentModification, (await Change().ExecuteAsync(user, here, New, code)).Error);
        Assert.Empty(_settings.Told);
        Assert.True(_store.Accounts.ContainsKey(Old));
    }

    private async Task<(Guid User, Guid Session)> SignInAsync(string email)
    {
        _clock.Advance(RequestEmailVerificationUseCase.ThrottleWindow);
        Assert.True((await Request().ExecuteAsync(email)).IsSuccess);
        Result<EmailSignInResult> result = await new VerifyEmailUseCase(_store, _store, _store, _issuer, _clock, _store)
            .ExecuteAsync(email, _sender.Sent[^1].Code);
        return (result.Value.UserId, _issuer.SessionIds[^1]!.Value);
    }

    private RequestEmailVerificationUseCase Request() => new(_store, _store, _store, _sender, _clock, new SignInCodeBudget());

    private SendEmailChangeCodeUseCase Send() => new(_store, _settings, Request());

    private ChangeEmailUseCase Change() => new(_store, _store, _store, _settings, _settings, _store, _store, _clock);

    private sealed class Settings : IReservedEmails, IEmailChangeNotifier
    {
        public string? Reserved { get; set; }

        public List<string> Told { get; } = [];

        public bool Contains(EmailAddress email) => email.Value == Reserved;

        public Task NotifyAsync(EmailAddress oldEmail)
        {
            Told.Add(oldEmail.Value);
            return Task.CompletedTask;
        }
    }
}
