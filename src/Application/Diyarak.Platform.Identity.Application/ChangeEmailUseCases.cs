using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>The address the signed-in user's account belongs to.</summary>
public sealed class GetMyEmailUseCase(IEmailAccountRepository accounts)
{
    public async Task<EmailAddress?> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default) =>
        (await accounts.FindByUserAsync(userId, cancellationToken))?.Email;
}

/// <summary>Sends a code to the address that somebody wants to move their account to (ADR-0269).</summary>
public sealed class SendEmailChangeCodeUseCase(
    IEmailAccountRepository accounts,
    IReservedEmails reserved,
    RequestEmailVerificationUseCase request)
{
    /// <returns>The expiry time of the issued code.</returns>
    public async Task<Result<DateTimeOffset>> ExecuteAsync(Guid userId, string? newEmail, CancellationToken cancellationToken = default)
    {
        Result<EmailAccount> account = await EmailChange.FindAccountAsync(accounts, reserved, userId, newEmail, cancellationToken);

        // Whether the address has an account is told only to somebody who proved that it is theirs.
        return account.IsSuccess
            ? await request.ExecuteAsync(newEmail, cancellationToken)
            : Result.Failure<DateTimeOffset>(account.Error);
    }
}

/// <summary>
/// Moves the account to an address that the user proves with a code, and signs their other devices out
/// (ADR-0269). The old address is told, and opens the account no more.
/// </summary>
public sealed class ChangeEmailUseCase(
    IEmailVerificationChallengeRepository challenges,
    IEmailAccountRepository accounts,
    IUserSessionRepository sessions,
    IReservedEmails reserved,
    IEmailChangeNotifier notifier,
    IEmailTransferRepository transfers,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid userId,
        Guid? currentSessionId,
        string? newEmail,
        string? code,
        CancellationToken cancellationToken = default)
    {
        Result<EmailAccount> found = await EmailChange.FindAccountAsync(accounts, reserved, userId, newEmail, cancellationToken);
        if (!found.IsSuccess)
            return Result.Failure(found.Error);

        DateTimeOffset now = timeProvider.GetUtcNow();
        Result<EmailAddress> entered = await EmailCodeCheck.EnterAsync(challenges, unitOfWork, newEmail, code, now, cancellationToken);
        if (!entered.IsSuccess)
            return Result.Failure(entered.Error);

        if (await accounts.FindAsync(entered.Value, cancellationToken) is not null)
        {
            // The code is used up all the same.
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure(EmailAuthenticationErrors.EmailTaken);
        }

        EmailAccount account = found.Value;
        await accounts.ChangeEmailAsync(account, entered.Value, cancellationToken);

        await transfers.StopAsync(userId, cancellationToken);
        await EmailChange.EndSessionsAsync(sessions, userId, currentSessionId, now, cancellationToken);

        // Nothing is saved when somebody signed up with the address or a device renewed its session meanwhile.
        if (!await unitOfWork.SaveChangesAsync(cancellationToken))
            return Result.Failure(EmailAuthenticationErrors.ConcurrentModification);

        await notifier.NotifyAsync(account.Email);
        return Result.Success();
    }
}

internal static class EmailChange
{
    /// <summary>Stages the end of the account's sessions, but for one.</summary>
    internal static async Task EndSessionsAsync(
        IUserSessionRepository sessions,
        Guid userId,
        Guid? except,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (UserSession active in await sessions.ListActiveAsync(userId, now, cancellationToken))
        {
            if (active.Id == except || await sessions.FindAsync(active.Id, cancellationToken) is not { } session)
                continue;

            session.Revoke(now);
            await sessions.UpdateAsync(session, cancellationToken);
        }
    }

    internal static async Task<Result<EmailAccount>> FindAccountAsync(
        IEmailAccountRepository accounts,
        IReservedEmails reserved,
        Guid userId,
        string? newEmail,
        CancellationToken cancellationToken)
    {
        if (!EmailAddress.TryCreate(newEmail, out EmailAddress? email))
            return Result.Failure<EmailAccount>(EmailAuthenticationErrors.InvalidEmail);

        if (await accounts.FindByUserAsync(userId, cancellationToken) is not { } account)
            return Result.Failure<EmailAccount>(EmailAuthenticationErrors.NoAccount);

        if (account.Email == email)
            return Result.Failure<EmailAccount>(EmailAuthenticationErrors.SameEmail);

        // Whoever got the old address next would be an administrator by signing in.
        return reserved.Contains(account.Email)
            ? Result.Failure<EmailAccount>(EmailAuthenticationErrors.ReservedEmail)
            : Result.Success(account);
    }
}
