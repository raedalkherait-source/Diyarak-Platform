using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>How much the codes, each a paid message, may cost while somebody abuses them (ADR-0123).</summary>
/// <param name="UnusedNewNumberCodesPerHour">
/// Codes sent to phone numbers without an account that nobody used, after which such numbers wait.
/// </param>
/// <param name="UnusedNewNumberCodesPerDay">The same for a day, which is what an attack that lasts can cost (ADR-0289).</param>
public sealed record SignInCodeBudget(
    int UnusedNewNumberCodesPerHour = SignInCodeBudget.DefaultUnusedNewNumberCodesPerHour,
    int UnusedNewNumberCodesPerDay = SignInCodeBudget.DefaultUnusedNewNumberCodesPerDay)
{
    public const int DefaultUnusedNewNumberCodesPerHour = 100;

    public const int DefaultUnusedNewNumberCodesPerDay = 300;
}

public sealed class RequestPhoneVerificationUseCase
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan ThrottleWindow = TimeSpan.FromMinutes(15);

    public const int MaximumCodesPerWindow = 3;

    /// <summary>Codes are kept for as long (<see cref="PurgeStaleSignInDataUseCase.ChallengeRetention"/>).</summary>
    public static readonly TimeSpan DailyWindow = TimeSpan.FromDays(1);

    public const int MaximumCodesPerDay = 10;

    public static readonly TimeSpan BudgetWindow = TimeSpan.FromHours(1);

    private readonly IPhoneVerificationChallengeRepository _challenges;
    private readonly IPhoneAccountRepository _accounts;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IOtpSender _sender;
    private readonly TimeProvider _timeProvider;
    private readonly SignInCodeBudget _budget;

    public RequestPhoneVerificationUseCase(
        IPhoneVerificationChallengeRepository challenges,
        IPhoneAccountRepository accounts,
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
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        if (!PhoneNumber.TryCreate(phoneNumber, out PhoneNumber? phone) || !SignInNumbers.CanReceiveCode(phone))
        {
            return Result.Failure<DateTimeOffset>(
                PhoneAuthenticationErrors.InvalidPhoneNumber);
        }

        // Requests at the same moment would otherwise all pass the limits, and each message costs money.
        Result<(PhoneVerificationChallenge Challenge, string Code)> issued = await _unitOfWork.ExecuteAloneAsync(
            phone,
            token => IssueAsync(phone, token),
            cancellationToken);

        if (!issued.IsSuccess)
            return Result.Failure<DateTimeOffset>(issued.Error);

        (PhoneVerificationChallenge challenge, string code) = issued.Value;

        try
        {
            // Not cancelled with the request: the provider may have sent, and charged for, the message
            // already. Its own timeout ends the attempt, so a provider that hangs is noticed (ADR-0120).
            await _sender.SendAsync(phone, code, CancellationToken.None);
        }
        catch (OtpDeliveryException)
        {
            // The stored challenge still counts towards the per-phone throttle, which also limits
            // retries against a failing provider. The mark shows moderators that codes do not arrive.
            challenge.MarkDeliveryFailed();
            await _challenges.UpdateAsync(challenge, CancellationToken.None);
            await _unitOfWork.SaveChangesAsync(CancellationToken.None);
            return Result.Failure<DateTimeOffset>(
                PhoneAuthenticationErrors.DeliveryFailed);
        }

        return Result.Success(challenge.ExpiresAt);
    }

    /// <summary>Stores a new code when the limits allow another message.</summary>
    private async Task<Result<(PhoneVerificationChallenge Challenge, string Code)>> IssueAsync(
        PhoneNumber phone,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();

        int recentCount = await _challenges.CountIssuedSinceAsync(
            phone,
            now - ThrottleWindow,
            cancellationToken);

        if (recentCount >= MaximumCodesPerWindow)
        {
            return Result.Failure<(PhoneVerificationChallenge, string)>(
                PhoneAuthenticationErrors.TooManyRequests);
        }

        if (await _challenges.CountIssuedSinceAsync(phone, now - DailyWindow, cancellationToken) >= MaximumCodesPerDay)
        {
            return Result.Failure<(PhoneVerificationChallenge, string)>(
                PhoneAuthenticationErrors.DailyLimitReached);
        }

        // People with an account can always sign in, whatever somebody does with other numbers.
        if (await _accounts.FindAsync(phone, cancellationToken) is null)
        {
            if (await _challenges.CountUnusedByNewNumbersSinceAsync(now - DailyWindow, cancellationToken) >= _budget.UnusedNewNumberCodesPerDay)
            {
                return Result.Failure<(PhoneVerificationChallenge, string)>(
                    PhoneAuthenticationErrors.NewNumbersPausedForTheDay);
            }

            if (await _challenges.CountUnusedByNewNumbersSinceAsync(now - BudgetWindow, cancellationToken) >= _budget.UnusedNewNumberCodesPerHour)
            {
                return Result.Failure<(PhoneVerificationChallenge, string)>(
                    PhoneAuthenticationErrors.NewNumbersPaused);
            }
        }

        Guid challengeId = Guid.NewGuid();
        string code = PhoneVerificationCode.Generate();

        var challenge = PhoneVerificationChallenge.Issue(
            challengeId,
            phone,
            PhoneVerificationCode.Hash(challengeId, code),
            now,
            CodeLifetime);

        await _challenges.AddAsync(challenge, cancellationToken);

        if (!await _unitOfWork.SaveChangesAsync(cancellationToken))
        {
            return Result.Failure<(PhoneVerificationChallenge, string)>(
                PhoneAuthenticationErrors.ConcurrentModification);
        }

        return Result.Success((challenge, code));
    }
}
