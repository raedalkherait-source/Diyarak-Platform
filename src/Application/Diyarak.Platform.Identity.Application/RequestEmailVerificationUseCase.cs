using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>How much the codes, each a paid message, may cost while somebody abuses them (ADR-0123).</summary>
/// <param name="UnusedNewAddressCodesPerHour">
/// Codes sent to email addresses without an account that nobody used, after which such addresses wait.
/// </param>
public sealed record SignInCodeBudget(int UnusedNewAddressCodesPerHour = SignInCodeBudget.DefaultUnusedNewAddressCodesPerHour)
{
    public const int DefaultUnusedNewAddressCodesPerHour = 100;

    /// <summary>Unused codes take at most half of what the mailbox sends in an hour (0 when nobody knows), so people with an account get theirs (ADR-0296).</summary>
    public static SignInCodeBudget Within(int unusedNewAddressCodesPerHour, int mailboxHourlyLimit) =>
        new(mailboxHourlyLimit == 0 ? unusedNewAddressCodesPerHour : Math.Min(unusedNewAddressCodesPerHour, Math.Max(1, mailboxHourlyLimit / 2)));
}

public sealed class RequestEmailVerificationUseCase
{
    /// <summary>A mail server that does not know the sender yet may hold a message back for some minutes (ADR-0300).</summary>
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan ThrottleWindow = TimeSpan.FromMinutes(15);

    public const int MaximumCodesPerWindow = 3;

    /// <summary>Codes are kept for as long (<see cref="PurgeStaleSignInDataUseCase.ChallengeRetention"/>).</summary>
    public static readonly TimeSpan DailyWindow = TimeSpan.FromDays(1);

    public const int MaximumCodesPerDay = 10;

    public static readonly TimeSpan BudgetWindow = TimeSpan.FromHours(1);

    private readonly IEmailVerificationChallengeRepository _challenges;
    private readonly IEmailAccountRepository _accounts;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IOtpSender _sender;
    private readonly TimeProvider _timeProvider;
    private readonly SignInCodeBudget _budget;

    public RequestEmailVerificationUseCase(
        IEmailVerificationChallengeRepository challenges,
        IEmailAccountRepository accounts,
        IIdentityUnitOfWork unitOfWork,
        IOtpSender sender,
        TimeProvider timeProvider,
        SignInCodeBudget budget)
    {
        ArgumentNullException.ThrowIfNull(challenges);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(budget);

        _challenges = challenges;
        _accounts = accounts;
        _unitOfWork = unitOfWork;
        _sender = sender;
        _timeProvider = timeProvider;
        _budget = budget;
    }

    /// <returns>The expiry time of the issued code.</returns>
    public async Task<Result<DateTimeOffset>> ExecuteAsync(
        string? enteredEmail,
        CancellationToken cancellationToken = default)
    {
        if (!EmailAddress.TryCreate(enteredEmail, out EmailAddress? email))
        {
            return Result.Failure<DateTimeOffset>(
                EmailAuthenticationErrors.InvalidEmail);
        }

        // Requests at the same moment would otherwise all pass the limits, and too many messages end the trust of other mail servers.
        Result<(EmailVerificationChallenge Challenge, string Code)> issued = await _unitOfWork.ExecuteAloneAsync(
            email,
            token => IssueAsync(email, token),
            cancellationToken);

        if (!issued.IsSuccess)
            return Result.Failure<DateTimeOffset>(issued.Error);

        (EmailVerificationChallenge challenge, string code) = issued.Value;

        try
        {
            // Not cancelled with the request: the mail server may have taken the message
            // already. Its own timeout ends the attempt, so a server that hangs is noticed (ADR-0120).
            await _sender.SendAsync(email, code, CancellationToken.None);
        }
        catch (OtpDeliveryException exception) when (exception.RecipientRefused)
        {
            // Mostly a typing mistake. Only many in a row tell moderators that it is the server's fault (ADR-0302).
            challenge.MarkAddressRefused();
            await SaveAsync(challenge);
            return Result.Failure<DateTimeOffset>(EmailAuthenticationErrors.AddressRefused);
        }
        catch (OtpDeliveryException)
        {
            // The stored challenge still counts towards the per-email throttle, which also limits
            // retries against a failing server. The mark shows moderators that codes do not arrive.
            challenge.MarkDeliveryFailed();
            await SaveAsync(challenge);
            return Result.Failure<DateTimeOffset>(
                EmailAuthenticationErrors.DeliveryFailed);
        }

        return Result.Success(challenge.ExpiresAt);
    }

    private async Task SaveAsync(EmailVerificationChallenge challenge)
    {
        await _challenges.UpdateAsync(challenge, CancellationToken.None);
        await _unitOfWork.SaveChangesAsync(CancellationToken.None);
    }

    /// <summary>Stores a new code when the limits allow another message.</summary>
    private async Task<Result<(EmailVerificationChallenge Challenge, string Code)>> IssueAsync(
        EmailAddress email,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();

        int recentCount = await _challenges.CountIssuedSinceAsync(
            email,
            now - ThrottleWindow,
            cancellationToken);

        if (recentCount >= MaximumCodesPerWindow)
        {
            return Result.Failure<(EmailVerificationChallenge, string)>(
                EmailAuthenticationErrors.TooManyRequests);
        }

        if (await _challenges.CountIssuedSinceAsync(email, now - DailyWindow, cancellationToken) >= MaximumCodesPerDay)
        {
            return Result.Failure<(EmailVerificationChallenge, string)>(
                EmailAuthenticationErrors.DailyLimitReached);
        }

        // People with an account can always sign in, whatever somebody does with other addresses.
        if (await _accounts.FindAsync(email, cancellationToken) is null &&
            await _challenges.CountUnusedByNewAddressesSinceAsync(now - BudgetWindow, cancellationToken) >= _budget.UnusedNewAddressCodesPerHour)
        {
            return Result.Failure<(EmailVerificationChallenge, string)>(
                EmailAuthenticationErrors.NewAddressesPaused);
        }

        Guid challengeId = Guid.NewGuid();
        string code = EmailVerificationCode.Generate();

        var challenge = EmailVerificationChallenge.Issue(
            challengeId,
            email,
            EmailVerificationCode.Hash(challengeId, code),
            now,
            CodeLifetime);

        await _challenges.AddAsync(challenge, cancellationToken);

        if (!await _unitOfWork.SaveChangesAsync(cancellationToken))
        {
            return Result.Failure<(EmailVerificationChallenge, string)>(
                EmailAuthenticationErrors.ConcurrentModification);
        }

        return Result.Success((challenge, code));
    }
}
