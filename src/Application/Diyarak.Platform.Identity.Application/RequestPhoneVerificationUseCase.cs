using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

public sealed class RequestPhoneVerificationUseCase
{
    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(5);

    public static readonly TimeSpan ThrottleWindow = TimeSpan.FromMinutes(15);

    public const int MaximumCodesPerWindow = 3;

    private readonly IPhoneVerificationChallengeRepository _challenges;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IOtpSender _sender;
    private readonly TimeProvider _timeProvider;

    public RequestPhoneVerificationUseCase(
        IPhoneVerificationChallengeRepository challenges,
        IIdentityUnitOfWork unitOfWork,
        IOtpSender sender,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(challenges);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _challenges = challenges;
        _unitOfWork = unitOfWork;
        _sender = sender;
        _timeProvider = timeProvider;
    }

    /// <returns>The expiry time of the issued code.</returns>
    public async Task<Result<DateTimeOffset>> ExecuteAsync(
        string? phoneNumber,
        CancellationToken cancellationToken = default)
    {
        if (!PhoneNumber.TryCreate(phoneNumber, out PhoneNumber? phone))
        {
            return Result.Failure<DateTimeOffset>(
                PhoneAuthenticationErrors.InvalidPhoneNumber);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        int recentCount = await _challenges.CountIssuedSinceAsync(
            phone,
            now - ThrottleWindow,
            cancellationToken);

        if (recentCount >= MaximumCodesPerWindow)
        {
            return Result.Failure<DateTimeOffset>(
                PhoneAuthenticationErrors.TooManyRequests);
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
            return Result.Failure<DateTimeOffset>(
                PhoneAuthenticationErrors.ConcurrentModification);
        }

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
}
