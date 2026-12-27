using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>Uses up a code to prove possession of a phone number, without signing anybody in (ADR-0195).</summary>
public sealed class ConfirmPhoneUseCase(
    IPhoneVerificationChallengeRepository challenges,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(string? phoneNumber, string? code, CancellationToken cancellationToken = default)
    {
        Result<PhoneNumber> entered = await PhoneCodeCheck.EnterAsync(
            challenges, unitOfWork, phoneNumber, code, timeProvider.GetUtcNow(), cancellationToken);
        if (!entered.IsSuccess)
            return Result.Failure(entered.Error);

        return await unitOfWork.SaveChangesAsync(cancellationToken)
            ? Result.Success()
            : Result.Failure(PhoneAuthenticationErrors.ConcurrentModification);
    }
}

internal static class PhoneCodeCheck
{
    /// <summary>
    /// Checks an entered code. A wrong one is counted and saved at once; a right one is staged as used, and
    /// the caller saves it together with what it allows.
    /// </summary>
    internal static async Task<Result<PhoneNumber>> EnterAsync(
        IPhoneVerificationChallengeRepository challenges,
        IIdentityUnitOfWork unitOfWork,
        string? phoneNumber,
        string? code,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!PhoneNumber.TryCreate(phoneNumber, out PhoneNumber? phone))
            return Result.Failure<PhoneNumber>(PhoneAuthenticationErrors.InvalidPhoneNumber);

        if (!PhoneVerificationCode.IsWellFormed(code))
            return Result.Failure<PhoneNumber>(PhoneAuthenticationErrors.InvalidCodeFormat);

        PhoneVerificationChallenge? challenge = await challenges.GetLatestAsync(phone, cancellationToken);
        if (challenge is null)
            return Result.Failure<PhoneNumber>(PhoneAuthenticationErrors.VerificationFailed);

        PhoneVerificationOutcome outcome = challenge.Attempt(
            PhoneVerificationCode.Matches(challenge.Id, code!, challenge.CodeHash),
            now);

        await challenges.UpdateAsync(challenge, cancellationToken);

        if (outcome == PhoneVerificationOutcome.Verified)
            return Result.Success(phone);

        // Persist the failed-attempt counter before reporting failure.
        if (outcome is PhoneVerificationOutcome.InvalidCode or PhoneVerificationOutcome.TooManyAttempts)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Failure<PhoneNumber>(PhoneAuthenticationErrors.VerificationFailed);
    }
}
