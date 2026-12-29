using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>The number the signed-in user's account belongs to.</summary>
public sealed class GetMyPhoneUseCase(IPhoneAccountRepository accounts)
{
    public async Task<PhoneNumber?> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default) =>
        (await accounts.FindByUserAsync(userId, cancellationToken))?.PhoneNumber;
}

/// <summary>Sends a code to the number that somebody wants to move their account to (ADR-0269).</summary>
public sealed class SendPhoneChangeCodeUseCase(
    IPhoneAccountRepository accounts,
    IReservedPhoneNumbers reserved,
    RequestPhoneVerificationUseCase request)
{
    /// <returns>The expiry time of the issued code.</returns>
    public async Task<Result<DateTimeOffset>> ExecuteAsync(Guid userId, string? newPhoneNumber, CancellationToken cancellationToken = default)
    {
        Result<PhoneAccount> account = await PhoneChange.FindAccountAsync(accounts, reserved, userId, newPhoneNumber, cancellationToken);

        // Whether the number has an account is told only to somebody who proved that it is theirs.
        return account.IsSuccess
            ? await request.ExecuteAsync(newPhoneNumber, cancellationToken)
            : Result.Failure<DateTimeOffset>(account.Error);
    }
}

/// <summary>
/// Moves the account to a number that the user proves with a code, and signs their other devices out
/// (ADR-0269). The old number is told, and opens the account no more.
/// </summary>
public sealed class ChangePhoneUseCase(
    IPhoneVerificationChallengeRepository challenges,
    IPhoneAccountRepository accounts,
    IUserSessionRepository sessions,
    IReservedPhoneNumbers reserved,
    IPhoneChangeNotifier notifier,
    IPhoneTransferRepository transfers,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid userId,
        Guid? currentSessionId,
        string? newPhoneNumber,
        string? code,
        CancellationToken cancellationToken = default)
    {
        Result<PhoneAccount> found = await PhoneChange.FindAccountAsync(accounts, reserved, userId, newPhoneNumber, cancellationToken);
        if (!found.IsSuccess)
            return Result.Failure(found.Error);

        DateTimeOffset now = timeProvider.GetUtcNow();
        Result<PhoneNumber> entered = await PhoneCodeCheck.EnterAsync(challenges, unitOfWork, newPhoneNumber, code, now, cancellationToken);
        if (!entered.IsSuccess)
            return Result.Failure(entered.Error);

        if (await accounts.FindAsync(entered.Value, cancellationToken) is not null)
        {
            // The code is used up all the same.
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Failure(PhoneAuthenticationErrors.NumberTaken);
        }

        PhoneAccount account = found.Value;
        await accounts.ChangeNumberAsync(account, entered.Value, cancellationToken);

        await transfers.StopAsync(userId, cancellationToken);
        await PhoneChange.EndSessionsAsync(sessions, userId, currentSessionId, now, cancellationToken);

        // Nothing is saved when somebody signed up with the number or a device renewed its session meanwhile.
        if (!await unitOfWork.SaveChangesAsync(cancellationToken))
            return Result.Failure(PhoneAuthenticationErrors.ConcurrentModification);

        await notifier.NotifyAsync(account.PhoneNumber);
        return Result.Success();
    }
}

internal static class PhoneChange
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

    internal static async Task<Result<PhoneAccount>> FindAccountAsync(
        IPhoneAccountRepository accounts,
        IReservedPhoneNumbers reserved,
        Guid userId,
        string? newPhoneNumber,
        CancellationToken cancellationToken)
    {
        if (!PhoneNumber.TryCreate(newPhoneNumber, out PhoneNumber? phone))
            return Result.Failure<PhoneAccount>(PhoneAuthenticationErrors.InvalidPhoneNumber);

        if (await accounts.FindByUserAsync(userId, cancellationToken) is not { } account)
            return Result.Failure<PhoneAccount>(PhoneAuthenticationErrors.NoAccount);

        if (account.PhoneNumber == phone)
            return Result.Failure<PhoneAccount>(PhoneAuthenticationErrors.SameNumber);

        // Whoever got the old number next would be an administrator by signing in.
        return reserved.Contains(account.PhoneNumber)
            ? Result.Failure<PhoneAccount>(PhoneAuthenticationErrors.ReservedNumber)
            : Result.Success(account);
    }
}
