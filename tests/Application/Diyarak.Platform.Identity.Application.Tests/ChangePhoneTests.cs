using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

/// <summary>Moving an account to another phone number (ADR-0269).</summary>
public sealed class ChangePhoneTests
{
    private const string Old = "+963912345678";
    private const string New = "+963933222111";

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

        _store.Transfers[user] = new PhoneTransfer(user, PhoneNumber.Create("+963933222119"), _clock.GetUtcNow());
        Assert.True((await Send().ExecuteAsync(user, New)).IsSuccess);
        Assert.Equal(New, _sender.Sent[^1].Phone.Value);
        Assert.True((await Change().ExecuteAsync(user, here, New, _sender.Sent[^1].Code)).IsSuccess);

        Assert.Equal(New, (await new GetMyPhoneUseCase(_store).ExecuteAsync(user))?.Value);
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

        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, wrong.Error);
        Assert.Contains(_store.Challenges.Values, challenge => challenge.FailedAttempts == 1);
        Assert.True(_store.Accounts.ContainsKey(Old));
        Assert.Empty(_settings.Told);

        // The code of another number is not enough either.
        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, (await Change().ExecuteAsync(user, here, "+963933222112", code)).Error);
    }

    [Fact]
    public async Task Another_accounts_number_is_refused_once_it_is_proved()
    {
        (Guid user, Guid here) = await SignInAsync(Old);
        (Guid other, _) = await SignInAsync(New);
        _clock.Advance(TimeSpan.FromMinutes(1));

        Assert.True((await Send().ExecuteAsync(user, New)).IsSuccess);
        string code = _sender.Sent[^1].Code;
        Assert.Equal(PhoneAuthenticationErrors.NumberTaken, (await Change().ExecuteAsync(user, here, New, code)).Error);

        Assert.Equal(user, _store.Accounts[Old].UserId);
        Assert.Equal(other, _store.Accounts[New].UserId);
        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, (await Change().ExecuteAsync(user, here, New, code)).Error);
    }

    [Fact]
    public async Task The_same_number_an_administrators_and_an_account_without_one_are_refused_without_a_message()
    {
        (Guid user, _) = await SignInAsync(Old);
        int sent = _sender.Sent.Count;

        Assert.Equal(PhoneAuthenticationErrors.InvalidPhoneNumber, (await Send().ExecuteAsync(user, "0933222111")).Error);
        Assert.Equal(PhoneAuthenticationErrors.SameNumber, (await Send().ExecuteAsync(user, Old)).Error);
        Assert.Equal(PhoneAuthenticationErrors.NoAccount, (await Send().ExecuteAsync(Guid.NewGuid(), New)).Error);
        _settings.Reserved = Old;
        Assert.Equal(PhoneAuthenticationErrors.ReservedNumber, (await Send().ExecuteAsync(user, New)).Error);
        Assert.Equal(PhoneAuthenticationErrors.ReservedNumber, (await Change().ExecuteAsync(user, null, New, "123456")).Error);
        Assert.Equal(sent, _sender.Sent.Count);
    }

    [Fact]
    public async Task A_conflict_changes_nothing_and_tells_nobody()
    {
        (Guid user, Guid here) = await SignInAsync(Old);
        await Send().ExecuteAsync(user, New);
        string code = _sender.Sent[^1].Code;

        _store.FailNextSave = true;
        Assert.Equal(PhoneAuthenticationErrors.ConcurrentModification, (await Change().ExecuteAsync(user, here, New, code)).Error);
        Assert.Empty(_settings.Told);
        Assert.True(_store.Accounts.ContainsKey(Old));
    }

    private async Task<(Guid User, Guid Session)> SignInAsync(string phone)
    {
        _clock.Advance(RequestPhoneVerificationUseCase.ThrottleWindow);
        Assert.True((await Request().ExecuteAsync(phone)).IsSuccess);
        Result<PhoneSignInResult> result = await new VerifyPhoneUseCase(_store, _store, _store, _issuer, _clock, _store)
            .ExecuteAsync(phone, _sender.Sent[^1].Code);
        return (result.Value.UserId, _issuer.SessionIds[^1]!.Value);
    }

    private RequestPhoneVerificationUseCase Request() => new(_store, _store, _store, _sender, _clock, new SignInCodeBudget());

    private SendPhoneChangeCodeUseCase Send() => new(_store, _settings, Request());

    private ChangePhoneUseCase Change() => new(_store, _store, _store, _settings, _settings, _store, _store, _clock);

    private sealed class Settings : IReservedPhoneNumbers, IPhoneChangeNotifier
    {
        public string? Reserved { get; set; }

        public List<string> Told { get; } = [];

        public bool Contains(PhoneNumber phoneNumber) => phoneNumber.Value == Reserved;

        public Task NotifyAsync(PhoneNumber oldNumber)
        {
            Told.Add(oldNumber.Value);
            return Task.CompletedTask;
        }
    }
}
