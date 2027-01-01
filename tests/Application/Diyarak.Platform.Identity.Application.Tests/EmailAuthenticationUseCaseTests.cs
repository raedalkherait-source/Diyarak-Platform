using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Platform.Identity.Application.Tests;

public sealed class EmailAuthenticationUseCaseTests
{
    private const string Email = "u963912345678@example.test";

    private readonly InMemoryIdentityStore _store = new();
    private readonly CapturingOtpSender _sender = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero));
    private readonly FakeTokenIssuer _issuer = new();

    [Fact]
    public async Task Request_sends_six_digit_code_and_stores_only_its_hash()
    {
        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Email);

        Assert.True(result.IsSuccess);
        Assert.Equal(_clock.GetUtcNow() + RequestEmailVerificationUseCase.CodeLifetime, result.Value);

        (var email, string code) = Assert.Single(_sender.Sent);
        Assert.Equal(Email, email.Value);
        Assert.Matches("^[0-9]{6}$", code);

        EmailVerificationChallenge challenge = Assert.Single(_store.Challenges.Values);
        Assert.DoesNotContain(code, challenge.CodeHash, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0912345678")]
    [InlineData("+963 912 345 678")]
    public async Task Request_rejects_non_e164_emails(string? email)
    {
        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(email);

        Assert.Equal(EmailAuthenticationErrors.InvalidEmail, result.Error);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Request_is_throttled_per_email_within_window()
    {
        RequestEmailVerificationUseCase useCase = CreateRequest();

        for (int i = 0; i < RequestEmailVerificationUseCase.MaximumCodesPerWindow; i++)
            Assert.True((await useCase.ExecuteAsync(Email)).IsSuccess);

        Result<DateTimeOffset> throttled = await useCase.ExecuteAsync(Email);
        Assert.Equal(EmailAuthenticationErrors.TooManyRequests, throttled.Error);

        _clock.Advance(RequestEmailVerificationUseCase.ThrottleWindow + TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync(Email)).IsSuccess);
    }

    [Fact]
    public async Task Requests_at_the_same_moment_do_not_pass_the_limit()
    {
        RequestEmailVerificationUseCase useCase = CreateRequest();

        Result<DateTimeOffset>[] results = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => useCase.ExecuteAsync(Email)));

        Assert.Equal(RequestEmailVerificationUseCase.MaximumCodesPerWindow, results.Count(result => result.IsSuccess));
        Assert.Equal(RequestEmailVerificationUseCase.MaximumCodesPerWindow, _sender.Sent.Count);
    }

    [Fact]
    public async Task One_number_gets_ten_codes_a_day()
    {
        RequestEmailVerificationUseCase useCase = CreateRequest();
        for (int i = 0; i < RequestEmailVerificationUseCase.MaximumCodesPerDay; i++)
        {
            Assert.True((await useCase.ExecuteAsync(Email)).IsSuccess);
            _clock.Advance(TimeSpan.FromMinutes(20));
        }

        Assert.Equal(EmailAuthenticationErrors.DailyLimitReached, (await useCase.ExecuteAsync(Email)).Error);
        Assert.Equal(10, _sender.Sent.Count);
        Assert.True((await useCase.ExecuteAsync("u963933333333@example.test")).IsSuccess);

        // The first code leaves the window a day after it was sent.
        _clock.Advance(TimeSpan.FromDays(1) - TimeSpan.FromMinutes(200) + TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync(Email)).IsSuccess);
        Assert.Equal(EmailAuthenticationErrors.DailyLimitReached, (await useCase.ExecuteAsync(Email)).Error);
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(50, 25)]
    [InlineData(500, 100)]
    public void Unused_codes_take_at_most_half_of_what_the_mailbox_sends(int mailboxHourlyLimit, int expected) =>
        Assert.Equal(expected, SignInCodeBudget.Within(100, mailboxHourlyLimit).UnusedNewAddressCodesPerHour);

    [Fact]
    public async Task New_numbers_wait_while_too_many_codes_go_unused()
    {
        // Somebody who signs in leaves the budget alone, and so does a code that no provider took.
        string code = await RequestCodeAsync();
        Assert.True((await CreateVerify().ExecuteAsync(Email, code)).IsSuccess);
        _sender.Fail = true;
        await CreateRequest().ExecuteAsync("u963933333330@example.test");
        _sender.Fail = false;

        RequestEmailVerificationUseCase useCase = CreateRequest(newEmailCodesPerHour: 2);
        Assert.True((await useCase.ExecuteAsync("u963933333331@example.test")).IsSuccess);
        Assert.True((await useCase.ExecuteAsync("u963933333332@example.test")).IsSuccess);

        Assert.Equal(EmailAuthenticationErrors.NewAddressesPaused, (await useCase.ExecuteAsync("u963933333333@example.test")).Error);
        Assert.Equal(3, _sender.Sent.Count);
        Assert.True((await useCase.ExecuteAsync(Email)).IsSuccess);

        _clock.Advance(RequestEmailVerificationUseCase.BudgetWindow + TimeSpan.FromSeconds(1));
        Assert.True((await useCase.ExecuteAsync("u963933333333@example.test")).IsSuccess);
    }

    [Fact]
    public async Task Request_does_not_send_when_challenge_cannot_be_saved()
    {
        _store.FailNextSave = true;

        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Email);

        Assert.Equal(EmailAuthenticationErrors.ConcurrentModification, result.Error);
        Assert.Empty(_sender.Sent);
    }

    [Fact]
    public async Task Request_reports_delivery_failure_and_still_counts_towards_throttle()
    {
        _sender.Fail = true;

        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Email);

        Assert.Equal(EmailAuthenticationErrors.DeliveryFailed, result.Error);
        Assert.True(Assert.Single(_store.Challenges).Value.DeliveryFailed);
        Assert.Equal(2, _store.SaveCount);
    }

    [Fact]
    public async Task An_address_that_the_server_refuses_is_no_fault_of_the_server()
    {
        (_sender.Fail, _sender.RefuseRecipient) = (true, true);

        Assert.Equal(EmailAuthenticationErrors.AddressRefused, (await CreateRequest().ExecuteAsync(Email)).Error);
        EmailVerificationChallenge challenge = Assert.Single(_store.Challenges).Value;
        Assert.Equal((false, true), (challenge.DeliveryFailed, challenge.AddressRefused));
        Assert.Equal(2, _store.SaveCount);
    }

    [Fact]
    public async Task A_sent_code_is_not_marked_and_a_leaving_visitor_does_not_cancel_it()
    {
        using var visitor = new CancellationTokenSource();

        Result<DateTimeOffset> result = await CreateRequest().ExecuteAsync(Email, visitor.Token);

        Assert.True(result.IsSuccess);
        Assert.False(_sender.Cancellable);
        Assert.False(Assert.Single(_store.Challenges).Value.DeliveryFailed);
    }

    [Fact]
    public async Task Verify_with_correct_code_creates_account_mapping_and_token()
    {
        string code = await RequestCodeAsync();

        Result<EmailSignInResult> result = await CreateVerify().ExecuteAsync(Email, code);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.IsNewUser);
        Assert.NotEqual(Guid.Empty, result.Value.UserId);
        Assert.Equal($"token-for-{result.Value.UserId:N}", result.Value.AccessToken.Value);

        EmailAccount account = Assert.Single(_store.Accounts.Values);
        Assert.Equal(result.Value.UserId, account.UserId);

        (ExternalIdentity identity, Guid mappedUserId) = Assert.Single(_store.Mappings);
        Assert.Equal(_issuer.Issuer, identity.Issuer);
        Assert.Equal(result.Value.UserId.ToString("D"), identity.Subject);
        Assert.Equal(result.Value.UserId, mappedUserId);
    }

    [Fact]
    public async Task Verify_for_existing_account_returns_same_user()
    {
        Result<EmailSignInResult> first =
            await CreateVerify().ExecuteAsync(Email, await RequestCodeAsync());

        _clock.Advance(TimeSpan.FromMinutes(1));

        Result<EmailSignInResult> second =
            await CreateVerify().ExecuteAsync(Email, await RequestCodeAsync());

        Assert.True(second.IsSuccess);
        Assert.False(second.Value.IsNewUser);
        Assert.Equal(first.Value.UserId, second.Value.UserId);
        Assert.Single(_store.Accounts);
        Assert.Single(_store.Mappings);
    }

    [Fact]
    public async Task Verify_code_cannot_be_used_twice()
    {
        string code = await RequestCodeAsync();
        VerifyEmailUseCase useCase = CreateVerify();

        Assert.True((await useCase.ExecuteAsync(Email, code)).IsSuccess);

        Result<EmailSignInResult> replay = await useCase.ExecuteAsync(Email, code);
        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, replay.Error);
    }

    [Fact]
    public async Task Verify_wrong_code_persists_failed_attempt_and_locks_after_maximum()
    {
        string code = await RequestCodeAsync();
        string wrong = code == "000000" ? "111111" : "000000";
        VerifyEmailUseCase useCase = CreateVerify();

        for (int i = 0; i < EmailVerificationChallenge.MaximumFailedAttempts; i++)
        {
            Result<EmailSignInResult> failure = await useCase.ExecuteAsync(Email, wrong);
            Assert.Equal(EmailAuthenticationErrors.VerificationFailed, failure.Error);
        }

        Assert.Equal(
            EmailVerificationChallenge.MaximumFailedAttempts,
            Assert.Single(_store.Challenges.Values).FailedAttempts);

        Result<EmailSignInResult> locked = await useCase.ExecuteAsync(Email, code);
        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, locked.Error);
        Assert.Empty(_store.Accounts);
    }

    [Fact]
    public async Task Verify_expired_code_fails()
    {
        string code = await RequestCodeAsync();
        _clock.Advance(RequestEmailVerificationUseCase.CodeLifetime);

        Result<EmailSignInResult> result = await CreateVerify().ExecuteAsync(Email, code);

        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, result.Error);
    }

    [Fact]
    public async Task A_code_that_arrives_after_the_next_one_was_asked_for_works()
    {
        string first = await RequestCodeAsync();
        _clock.Advance(TimeSpan.FromMinutes(9));
        await RequestCodeAsync();
        _clock.Advance(TimeSpan.FromMinutes(5));

        Assert.True((await CreateVerify().ExecuteAsync(Email, first)).IsSuccess);
    }

    [Fact]
    public async Task A_used_code_ends_all_that_were_sent_before_it_was_used()
    {
        string[] codes = await RequestDifferentCodesAsync(2, TimeSpan.FromMinutes(14));
        VerifyEmailUseCase useCase = CreateVerify();
        Assert.True((await useCase.ExecuteAsync(Email, codes[0])).IsSuccess);

        // The used code is older than any that still works by now, and still counts.
        _clock.Advance(TimeSpan.FromMinutes(14));
        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, (await useCase.ExecuteAsync(Email, codes[1])).Error);

        Assert.True((await useCase.ExecuteAsync(Email, await RequestCodeAsync())).IsSuccess);
    }

    [Fact]
    public async Task More_codes_do_not_give_more_guesses()
    {
        string[] codes = await RequestDifferentCodesAsync(3, TimeSpan.FromMinutes(1));
        string wrong = Enumerable.Range(0, 4).Select(digit => new string((char)('0' + digit), 6)).First(guess => !codes.Contains(guess));
        VerifyEmailUseCase useCase = CreateVerify();

        for (int i = 0; i < EmailVerificationChallenge.MaximumFailedAttempts; i++)
            await useCase.ExecuteAsync(Email, wrong);

        foreach (string code in codes)
            Assert.Equal(EmailAuthenticationErrors.VerificationFailed, (await useCase.ExecuteAsync(Email, code)).Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12a456")]
    public async Task Verify_rejects_malformed_codes_without_touching_challenge(string? code)
    {
        await RequestCodeAsync();

        Result<EmailSignInResult> result = await CreateVerify().ExecuteAsync(Email, code);

        Assert.Equal(EmailAuthenticationErrors.InvalidCodeFormat, result.Error);
        Assert.Equal(0, Assert.Single(_store.Challenges.Values).FailedAttempts);
    }

    [Fact]
    public async Task Verify_without_requested_code_fails()
    {
        Result<EmailSignInResult> result = await CreateVerify().ExecuteAsync(Email, "123456");

        Assert.Equal(EmailAuthenticationErrors.VerificationFailed, result.Error);
    }

    [Fact]
    public async Task Verify_reports_conflict_when_commit_fails()
    {
        string code = await RequestCodeAsync();
        _store.FailNextSave = true;

        Result<EmailSignInResult> result = await CreateVerify().ExecuteAsync(Email, code);

        Assert.Equal(EmailAuthenticationErrors.ConcurrentModification, result.Error);
        Assert.Empty(_store.Accounts);
    }

    private async Task<string[]> RequestDifferentCodesAsync(int count, TimeSpan apart)
    {
        var codes = new List<string>();
        for (int i = 0; i < count; i++)
        {
            if (i > 0)
                _clock.Advance(apart);
            codes.Add(await RequestCodeAsync());
        }

        // Two codes are the same once in a million times.
        Assert.Equal(count, codes.Distinct().Count());
        return [.. codes];
    }

    private async Task<string> RequestCodeAsync()
    {
        Assert.True((await CreateRequest().ExecuteAsync(Email)).IsSuccess);
        return _sender.Sent[^1].Code;
    }

    private RequestEmailVerificationUseCase CreateRequest(int newEmailCodesPerHour = 100) =>
        new(_store, _store, _store, _sender, _clock, new SignInCodeBudget(newEmailCodesPerHour));

    private VerifyEmailUseCase CreateVerify() =>
        new(_store, _store, _store, _issuer, _clock);
}
