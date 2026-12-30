using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class PhoneAuthenticationUseCaseTests
{
    private const string Phone = "+963912345678";

    private readonly InMemoryIdentityStore _store = new();
    private readonly CapturingOtpSender _sender = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenIssuer _issuer = new();

    [Fact]
    public async Task Request_sends_six_digit_code_and_stores_only_its_hash()
    {
        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Phone);

        Assert.True(result.IsSuccess);
        Assert.Equal(_clock.GetUtcNow() + RequestPhoneVerificationUseCase.CodeLifetime, result.Value);

        (var phone, string code) = Assert.Single(_sender.Sent);
        Assert.Equal(Phone, phone.Value);
        Assert.Matches("^[0-9]{6}$", code);

        PhoneVerificationChallenge challenge = Assert.Single(_store.Challenges.Values);
        Assert.DoesNotContain(code, challenge.CodeHash, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0912345678")]
    [InlineData("+963 912 345 678")]
    public async Task Request_rejects_non_e164_phone_numbers(string? phone)
    {
        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(phone);

        Assert.Equal(PhoneAuthenticationErrors.InvalidPhoneNumber, result.Error);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Request_is_throttled_per_phone_within_window()
    {
        RequestPhoneVerificationUseCase useCase = CreateRequest();

        for (int i = 0; i < RequestPhoneVerificationUseCase.MaximumCodesPerWindow; i++)
            Assert.True((await useCase.ExecuteAsync(Phone)).IsSuccess);

        Result<DateTimeOffset> throttled = await useCase.ExecuteAsync(Phone);
        Assert.Equal(PhoneAuthenticationErrors.TooManyRequests, throttled.Error);

        _clock.Advance(RequestPhoneVerificationUseCase.ThrottleWindow + TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync(Phone)).IsSuccess);
    }

    [Fact]
    public async Task Requests_at_the_same_moment_do_not_pass_the_limit()
    {
        RequestPhoneVerificationUseCase useCase = CreateRequest();

        Result<DateTimeOffset>[] results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => useCase.ExecuteAsync(Phone)));

        Assert.Equal(RequestPhoneVerificationUseCase.MaximumCodesPerWindow, results.Count(result => result.IsSuccess));
        Assert.Equal(RequestPhoneVerificationUseCase.MaximumCodesPerWindow, _sender.Sent.Count);
    }

    [Fact]
    public async Task One_number_gets_ten_codes_a_day()
    {
        RequestPhoneVerificationUseCase useCase = CreateRequest();
        for (int i = 0; i < RequestPhoneVerificationUseCase.MaximumCodesPerDay; i++)
        {
            Assert.True((await useCase.ExecuteAsync(Phone)).IsSuccess);
            _clock.Advance(TimeSpan.FromMinutes(20));
        }

        Assert.Equal(PhoneAuthenticationErrors.DailyLimitReached, (await useCase.ExecuteAsync(Phone)).Error);
        Assert.Equal(10, _sender.Sent.Count);
        Assert.True((await useCase.ExecuteAsync("+963933333333")).IsSuccess);

        // The first code leaves the window a day after it was sent.
        _clock.Advance(TimeSpan.FromDays(1) - TimeSpan.FromMinutes(200) + TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync(Phone)).IsSuccess);
        Assert.Equal(PhoneAuthenticationErrors.DailyLimitReached, (await useCase.ExecuteAsync(Phone)).Error);
    }

    [Fact]
    public async Task New_numbers_wait_while_too_many_codes_go_unused()
    {
        // Somebody who signs in leaves the budget alone, and so does a code that no provider took.
        string code = await RequestCodeAsync();
        Assert.True((await CreateVerify().ExecuteAsync(Phone, code)).IsSuccess);
        _sender.Fail = true;
        await CreateRequest().ExecuteAsync("+963933333330");
        _sender.Fail = false;

        RequestPhoneVerificationUseCase useCase = CreateRequest(newNumberCodesPerHour: 2);
        Assert.True((await useCase.ExecuteAsync("+963933333331")).IsSuccess);
        Assert.True((await useCase.ExecuteAsync("+963933333332")).IsSuccess);

        Assert.Equal(PhoneAuthenticationErrors.NewNumbersPaused, (await useCase.ExecuteAsync("+963933333333")).Error);
        Assert.Equal(3, _sender.Sent.Count);
        Assert.True((await useCase.ExecuteAsync(Phone)).IsSuccess);

        _clock.Advance(RequestPhoneVerificationUseCase.BudgetWindow + TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync("+963933333333")).IsSuccess);
    }

    [Fact]
    public async Task New_numbers_wait_for_a_day_when_too_many_codes_go_unused_slowly()
    {
        string code = await RequestCodeAsync();
        Assert.True((await CreateVerify().ExecuteAsync(Phone, code)).IsSuccess);

        // Two an hour never reach the limit of the hour.
        RequestPhoneVerificationUseCase useCase = CreateRequest(newNumberCodesPerHour: 3, newNumberCodesPerDay: 4);
        for (int number = 1; number <= 4; number++)
        {
            Assert.True((await useCase.ExecuteAsync($"+96393333333{number}")).IsSuccess);
            _clock.Advance(TimeSpan.FromMinutes(30));
        }

        Assert.Equal(PhoneAuthenticationErrors.NewNumbersPausedForTheDay, (await useCase.ExecuteAsync("+963933333335")).Error);
        Assert.Equal(5, _sender.Sent.Count);
        Assert.True((await useCase.ExecuteAsync(Phone)).IsSuccess);

        // The first of the four is a day old.
        _clock.Advance(RequestPhoneVerificationUseCase.DailyWindow - TimeSpan.FromHours(2) + TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync("+963933333335")).IsSuccess);
    }

    [Theory]
    [InlineData("+963112223344")]
    [InlineData("+96393333333")]
    [InlineData("+9639333333333")]
    [InlineData("+881612345678")]
    [InlineData("+882161234567")]
    [InlineData("+979123456789")]
    [InlineData("+80012345678")]
    public async Task No_message_is_paid_for_a_number_that_is_no_mobile_phone(string number)
    {
        Assert.Equal(PhoneAuthenticationErrors.InvalidPhoneNumber, (await CreateRequest().ExecuteAsync(number)).Error);
        Assert.Empty(_sender.Sent);
        Assert.Empty(_store.Challenges);
    }

    [Theory]
    [InlineData("+963944123456")]
    [InlineData("+4915112345678")]
    [InlineData("+905321234567")]
    [InlineData("+9613123456")]
    [InlineData("+8613812345678")]
    public async Task People_in_every_country_get_a_code(string number) =>
        Assert.True((await CreateRequest().ExecuteAsync(number)).IsSuccess);

    [Fact]
    public async Task Request_does_not_send_when_challenge_cannot_be_saved()
    {
        _store.FailNextSave = true;

        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Phone);

        Assert.Equal(PhoneAuthenticationErrors.ConcurrentModification, result.Error);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Request_reports_delivery_failure_and_still_counts_towards_throttle()
    {
        _sender.Fail = true;

        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Phone);

        Assert.Equal(PhoneAuthenticationErrors.DeliveryFailed, result.Error);
        Assert.True(Assert.Single(_store.Challenges).Value.DeliveryFailed);
        Assert.Equal(2, _store.SaveCount);
    }

    [Fact]
    public async Task A_sent_code_is_not_marked_and_a_leaving_visitor_does_not_cancel_it()
    {
        using var visitor = new CancellationTokenSource();

        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Phone, visitor.Token);

        Assert.True(result.IsSuccess);
        Assert.False(_sender.Cancellable);
        Assert.False(Assert.Single(_store.Challenges).Value.DeliveryFailed);
    }

    [Fact]
    public async Task Verify_with_correct_code_creates_account_mapping_and_token()
    {
        string code = await RequestCodeAsync();

        Result<PhoneSignInResult> result = await CreateVerify().ExecuteAsync(Phone, code);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsNewUser);
        Assert.NotEqual(Guid.Empty, result.Value.UserId);
        Assert.Equal($"token-for-{result.Value.UserId:N}", result.Value.AccessToken.Value);

        PhoneAccount account = Assert.Single(_store.Accounts.Values);
        Assert.Equal(result.Value.UserId, account.UserId);

        (ExternalIdentity identity, Guid mappedUserId) = Assert.Single(_store.Mappings);
        Assert.Equal(_issuer.Issuer, identity.Issuer);
        Assert.Equal(result.Value.UserId.ToString("D"), identity.Subject);
        Assert.Equal(result.Value.UserId, mappedUserId);
    }

    [Fact]
    public async Task Verify_for_existing_account_returns_same_user()
    {
        Result<PhoneSignInResult> first =
            await CreateVerify().ExecuteAsync(Phone, await RequestCodeAsync());

        _clock.Advance(TimeSpan.FromMinutes(1));

        Result<PhoneSignInResult> second =
            await CreateVerify().ExecuteAsync(Phone, await RequestCodeAsync());

        Assert.True(second.IsSuccess);
        Assert.False(second.Value.IsNewUser);
        Assert.Equal(first.Value.UserId, second.Value.UserId);
        Assert.Single(_store.Accounts);
        Assert.Single(_store.Mappings);
    }

    [Fact]
    public async Task Confirming_a_number_uses_the_code_up_and_creates_no_account()
    {
        var confirm = new ConfirmPhoneUseCase(_store, _store, _clock);
        string code = await RequestCodeAsync();

        Assert.Equal(PhoneAuthenticationErrors.InvalidCodeFormat, (await confirm.ExecuteAsync(Phone, "12")).Error);
        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, (await confirm.ExecuteAsync(Phone, code == "111111" ? "222222" : "111111")).Error);
        Assert.Equal(1, Assert.Single(_store.Challenges.Values).FailedAttempts);
        Assert.True((await confirm.ExecuteAsync(Phone, code)).IsSuccess);
        Assert.Empty(_store.Accounts);

        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, (await confirm.ExecuteAsync(Phone, code)).Error);
        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, (await CreateVerify().ExecuteAsync(Phone, code)).Error);
    }

    [Fact]
    public async Task Verify_code_cannot_be_used_twice()
    {
        string code = await RequestCodeAsync();
        VerifyPhoneUseCase useCase = CreateVerify();

        Assert.True((await useCase.ExecuteAsync(Phone, code)).IsSuccess);

        Result<PhoneSignInResult> replay = await useCase.ExecuteAsync(Phone, code);
        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, replay.Error);
    }

    [Fact]
    public async Task Verify_wrong_code_persists_failed_attempt_and_locks_after_maximum()
    {
        string code = await RequestCodeAsync();
        string wrong = code == "000000" ? "111111" : "000000";
        VerifyPhoneUseCase useCase = CreateVerify();

        for (int i = 0; i < PhoneVerificationChallenge.MaximumFailedAttempts; i++)
        {
            Result<PhoneSignInResult> failure = await useCase.ExecuteAsync(Phone, wrong);
            Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, failure.Error);
        }

        Assert.Equal(
            PhoneVerificationChallenge.MaximumFailedAttempts,
            Assert.Single(_store.Challenges.Values).FailedAttempts);

        Result<PhoneSignInResult> locked = await useCase.ExecuteAsync(Phone, code);
        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, locked.Error);
        Assert.Empty(_store.Accounts);
    }

    [Fact]
    public async Task Verify_expired_code_fails()
    {
        string code = await RequestCodeAsync();
        _clock.Advance(RequestPhoneVerificationUseCase.CodeLifetime);

        Result<PhoneSignInResult> result = await CreateVerify().ExecuteAsync(Phone, code);

        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, result.Error);
    }

    [Fact]
    public async Task Verify_only_accepts_latest_code()
    {
        string firstCode = await RequestCodeAsync();
        _clock.Advance(TimeSpan.FromSeconds(30));
        string secondCode = await RequestCodeAsync();

        if (firstCode == secondCode)
            return;

        Result<PhoneSignInResult> stale = await CreateVerify().ExecuteAsync(Phone, firstCode);
        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, stale.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    public async Task Verify_rejects_malformed_codes_without_touching_challenge(string? code)
    {
        await RequestCodeAsync();

        Result<PhoneSignInResult> result = await CreateVerify().ExecuteAsync(Phone, code);

        Assert.Equal(PhoneAuthenticationErrors.InvalidCodeFormat, result.Error);
        Assert.Equal(0, Assert.Single(_store.Challenges.Values).FailedAttempts);
    }

    [Fact]
    public async Task Verify_without_requested_code_fails()
    {
        Result<PhoneSignInResult> result = await CreateVerify().ExecuteAsync(Phone, "123456");

        Assert.Equal(PhoneAuthenticationErrors.VerificationFailed, result.Error);
    }

    [Fact]
    public async Task Verify_reports_conflict_when_commit_fails()
    {
        string code = await RequestCodeAsync();
        _store.FailNextSave = true;

        Result<PhoneSignInResult> result = await CreateVerify().ExecuteAsync(Phone, code);

        Assert.Equal(PhoneAuthenticationErrors.ConcurrentModification, result.Error);
        Assert.Empty(_store.Accounts);
    }

    private async Task<string> RequestCodeAsync()
    {
        Assert.True((await CreateRequest().ExecuteAsync(Phone)).IsSuccess);
        return _sender.Sent[^1].Code;
    }

    private RequestPhoneVerificationUseCase CreateRequest(int newNumberCodesPerHour = 100, int newNumberCodesPerDay = 300) =>
        new(_store, _store, _store, _sender, _clock, new SignInCodeBudget(newNumberCodesPerHour, newNumberCodesPerDay));

    private VerifyPhoneUseCase CreateVerify() =>
        new(_store, _store, _store, _issuer, _clock);
}
