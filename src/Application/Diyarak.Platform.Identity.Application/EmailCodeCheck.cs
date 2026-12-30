using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

internal static class EmailCodeCheck
{
    /// <summary>
    /// Checks an entered code. A wrong one is counted and saved at once; a right one is staged as used, and
    /// the caller saves it together with what it allows.
    /// </summary>
    internal static async Task<Result<EmailAddress>> EnterAsync(
        IEmailVerificationChallengeRepository challenges,
        IIdentityUnitOfWork unitOfWork,
        string? enteredEmail,
        string? code,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!EmailAddress.TryCreate(enteredEmail, out EmailAddress? email))
            return Result.Failure<EmailAddress>(EmailAuthenticationErrors.InvalidEmail);

        if (!EmailVerificationCode.IsWellFormed(code))
            return Result.Failure<EmailAddress>(EmailAuthenticationErrors.InvalidCodeFormat);

        EmailVerificationChallenge? challenge = await challenges.GetLatestAsync(email, cancellationToken);
        if (challenge is null)
            return Result.Failure<EmailAddress>(EmailAuthenticationErrors.VerificationFailed);

        EmailVerificationOutcome outcome = challenge.Attempt(
            EmailVerificationCode.Matches(challenge.Id, code!, challenge.CodeHash),
            now);

        await challenges.UpdateAsync(challenge, cancellationToken);

        if (outcome == EmailVerificationOutcome.Verified)
            return Result.Success(email);

        // Persist the failed-attempt counter before reporting failure.
        if (outcome is EmailVerificationOutcome.InvalidCode or EmailVerificationOutcome.TooManyAttempts)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Failure<EmailAddress>(EmailAuthenticationErrors.VerificationFailed);
    }
}
