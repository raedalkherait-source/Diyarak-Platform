using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.Moderation;

/// <summary>An account that is to open with another address, unless somebody uses it first (ADR-0270).</summary>
/// <param name="UserId">The account.</param>
/// <param name="OldEmail">The address it opens with now.</param>
/// <param name="NewEmail">The address whose holder gets it.</param>
/// <param name="RequestedAt">When an administrator started the transfer.</param>
/// <param name="ReadyAt">From then on, signing in with the new address opens the account.</param>
/// <param name="ExpiresAt">From then on it does not any more.</param>
public sealed record AccountTransferItem(
    Guid UserId,
    string? OldEmail,
    string NewEmail,
    DateTimeOffset RequestedAt,
    DateTimeOffset ReadyAt,
    DateTimeOffset ExpiresAt);

public interface IAccountTransferRepository
{
    /// <summary>Oldest first, without those that have expired.</summary>
    public Task<IReadOnlyList<AccountTransferItem>> ListAsync(DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="false"/> when the account or the new address has a transfer already.</summary>
    public Task<bool> TryAddAsync(Guid userId, EmailAddress newEmail, DateTimeOffset requestedAt, CancellationToken cancellationToken = default);

    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Tells the old address of an account that it is to go to another one.</summary>
public interface IAccountTransferNotifier
{
    /// <summary>Does not fail: the transfer has started already.</summary>
    public Task NotifyStartedAsync(EmailAddress oldEmail);
}

public sealed class ListAccountTransfersUseCase(IAccountTransferRepository transfers, TimeProvider timeProvider)
{
    public Task<IReadOnlyList<AccountTransferItem>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        transfers.ListAsync(timeProvider.GetUtcNow(), cancellationToken);
}

/// <summary>
/// Starts the transfer of an account to somebody who lost its address and every device (ADR-0270). How
/// the administrator made sure that it is theirs goes into the log.
/// </summary>
public sealed class StartAccountTransferUseCase(
    IAccountTransferRepository transfers,
    IAccountDirectory directory,
    IConfiguredModerators configured,
    IAccountTransferNotifier notifier,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public const int MinimumReasonLength = 10;

    public const int MaximumReasonLength = 500;

    public async Task<Result> ExecuteAsync(
        string? from,
        string? to,
        string? reason,
        Guid administratorUserId,
        CancellationToken cancellationToken = default)
    {
        if (administratorUserId == Guid.Empty ||
            !EmailAddress.TryCreate(from, out EmailAddress? oldEmail) ||
            !EmailAddress.TryCreate(to, out EmailAddress? newEmail) ||
            oldEmail == newEmail)
        {
            return Result.Failure(AccountTransferErrors.InvalidRequest);
        }

        if (reason?.Trim() is not { Length: >= MinimumReasonLength and <= MaximumReasonLength } why)
            return Result.Failure(AccountTransferErrors.ReasonRequired);

        // Their addresses are in the server's settings and change there (ADR-0269).
        if (configured.Contains(oldEmail) || configured.Contains(newEmail))
            return Result.Failure(AccountTransferErrors.Administrator);

        if (await directory.FindUserIdAsync(oldEmail, cancellationToken) is not { } userId || userId == Guid.Empty)
            return Result.Failure(AccountTransferErrors.AccountNotFound);

        if (await directory.FindUserIdAsync(newEmail, cancellationToken) is not null)
            return Result.Failure(AccountTransferErrors.EmailTaken);

        Result started = await transactionRunner.ExecuteAsync(
            async token =>
            {
                DateTimeOffset now = timeProvider.GetUtcNow();
                if (!await transfers.TryAddAsync(userId, newEmail, now, token))
                    return Result.Failure(AccountTransferErrors.AlreadyStarted);

                await log.AppendAsync(
                    ModerationLogEntries.Create(now, administratorUserId, ModerationLogAction.AccountTransferStarted, ModerationLogSubject.Account, userId, why),
                    token);
                return Result.Success();
            },
            cancellationToken);

        if (started.IsSuccess)
            await notifier.NotifyStartedAsync(oldEmail);
        return started;
    }
}

public sealed class StopAccountTransferUseCase(
    IAccountTransferRepository transfers,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public Task<Result> ExecuteAsync(Guid userId, Guid administratorUserId, CancellationToken cancellationToken = default) =>
        transactionRunner.ExecuteAsync(
            async token =>
            {
                if (!await transfers.RemoveAsync(userId, token))
                    return Result.Failure(AccountTransferErrors.NotFound);

                await log.AppendAsync(
                    ModerationLogEntries.Create(timeProvider.GetUtcNow(), administratorUserId, ModerationLogAction.AccountTransferStopped, ModerationLogSubject.Account, userId),
                    token);
                return Result.Success();
            },
            cancellationToken);
}

public static class AccountTransferErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("moderation.transfer.invalid_request", "Enter two different email addresses in international format.");

    public static Error ReasonRequired { get; } =
        Error.Validation(
            "moderation.transfer.reason_required",
            $"Say in {StartAccountTransferUseCase.MinimumReasonLength} to {StartAccountTransferUseCase.MaximumReasonLength} characters how you know that the account is theirs.");

    public static Error Administrator { get; } =
        Error.Conflict("moderation.transfer.administrator", "An administrator's address changes in the server's settings.");

    public static Error AccountNotFound { get; } =
        Error.NotFound("moderation.transfer.account_not_found", "No account opens with the old email address.");

    public static Error EmailTaken { get; } =
        Error.Conflict("moderation.transfer.email_taken", "The new email address has an account already.");

    public static Error AlreadyStarted { get; } =
        Error.Conflict("moderation.transfer.already_started", "The account or the new email address has a transfer already.");

    public static Error NotFound { get; } =
        Error.NotFound("moderation.transfer.not_found", "This account has no transfer any more.");
}
