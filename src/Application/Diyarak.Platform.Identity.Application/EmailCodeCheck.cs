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

        // Messages may arrive late and in another order, so each code that still works is accepted, not only the newest (ADR-0300).
        // One that somebody used ends all from before it. It may itself have been sent a lifetime before the oldest that still works.
        IReadOnlyList<EmailVerificationChallenge> sent = await challenges.GetIssuedSinceAsync(
            email,
            now - (2 * RequestEmailVerificationUseCase.CodeLifetime),
            cancellationToken);
        DateTimeOffset? lastUse = sent.Max(challenge => challenge.ConsumedAt);
        EmailVerificationChallenge[] open = [.. sent.Where(challenge => challenge.IsOpen(now) && (lastUse is null || challenge.IssuedAt > lastUse))];

        if (Array.Find(open, challenge => EmailVerificationCode.Matches(challenge.Id, code!, challenge.CodeHash)) is { } entered)
        {
            entered.Attempt(codeMatches: true, now);
            await challenges.UpdateAsync(entered, cancellationToken);
            return Result.Success(email);
        }

        // A wrong code was a guess at each of them, so each counts it. More codes give nobody more guesses.
        foreach (EmailVerificationChallenge challenge in open)
        {
            challenge.Attempt(codeMatches: false, now);
            await challenges.UpdateAsync(challenge, cancellationToken);
        }

        // Persist the failed-attempt counters before reporting failure.
        if (open.Length > 0)
            await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Failure<EmailAddress>(EmailAuthenticationErrors.VerificationFailed);
    }
}
