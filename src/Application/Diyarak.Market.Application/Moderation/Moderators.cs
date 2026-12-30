using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.Moderation;

/// <summary>
/// An account an administrator made a moderator from the panel (ADR-0107). Moderators listed in
/// configuration are the administrators and are not stored.
/// </summary>
/// <param name="UserId">The moderator's account; the role ends with the account.</param>
/// <param name="AddedAt">When the role was given.</param>
/// <param name="AddedByUserId">The administrator who gave it.</param>
public sealed record Moderator(Guid UserId, DateTimeOffset AddedAt, Guid AddedByUserId);

/// <param name="Moderator">The stored moderator.</param>
/// <param name="Email">The account's verified email address.</param>
public sealed record ModeratorItem(Moderator Moderator, string? Email);

/// <param name="Configured">Administrators' email addresses from configuration; they cannot be removed here.</param>
/// <param name="Added">Moderators added from the panel, oldest first.</param>
public sealed record ModeratorList(IReadOnlyList<string> Configured, IReadOnlyList<ModeratorItem> Added);

public interface IModeratorRepository
{
    public Task<bool> IsModeratorAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Moderators added from the panel, oldest first, with their accounts' email addresses.</summary>
    public Task<IReadOnlyList<ModeratorItem>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="false"/> when the account is already a moderator (ADR-0161).</summary>
    public Task<bool> TryAddAsync(Moderator moderator, CancellationToken cancellationToken = default);

    /// <summary>Ends the account's moderator role; false when it had none.</summary>
    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Finds the account that signed in with an email address.</summary>
public interface IAccountDirectory
{
    public Task<Guid?> FindUserIdAsync(EmailAddress email, CancellationToken cancellationToken = default);
}

/// <summary>The moderators listed in configuration, who also manage the others (ADR-0107).</summary>
public interface IConfiguredModerators
{
    /// <summary>Email addresses, sorted.</summary>
    public IReadOnlyList<string> Emails { get; }

    public bool Contains(EmailAddress email);
}

public sealed class ListModeratorsUseCase(IModeratorRepository moderators, IConfiguredModerators configured)
{
    public async Task<ModeratorList> ExecuteAsync(CancellationToken cancellationToken = default) =>
        new(configured.Emails, await moderators.ListAsync(cancellationToken));
}

/// <summary>Makes the account that signed in with an email address a moderator.</summary>
public sealed class AddModeratorUseCase(
    IModeratorRepository moderators,
    IAccountDirectory directory,
    IConfiguredModerators configured,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public async Task<Result<Guid>> ExecuteAsync(
        string? enteredEmail,
        Guid administratorUserId,
        CancellationToken cancellationToken = default)
    {
        if (administratorUserId == Guid.Empty || !EmailAddress.TryCreate(enteredEmail, out EmailAddress? email))
            return Result.Failure<Guid>(ModeratorErrors.InvalidRequest);

        if (configured.Contains(email))
            return Result.Failure<Guid>(ModeratorErrors.AlreadyModerator);

        // Binding the role to the account, not the address, ends it with the account: a recycled
        // address signed up again is a different account.
        Guid? userId = await directory.FindUserIdAsync(email, cancellationToken);
        if (userId is not { } moderatorUserId || moderatorUserId == Guid.Empty)
            return Result.Failure<Guid>(ModeratorErrors.AccountNotFound);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                if (await moderators.IsModeratorAsync(moderatorUserId, token))
                    return Result.Failure<Guid>(ModeratorErrors.AlreadyModerator);

                DateTimeOffset now = timeProvider.GetUtcNow();
                if (!await moderators.TryAddAsync(new Moderator(moderatorUserId, now, administratorUserId), token))
                    return Result.Failure<Guid>(ModeratorErrors.AlreadyModerator);

                await log.AppendAsync(
                    ModerationLogEntries.Create(now, administratorUserId, ModerationLogAction.ModeratorAdded, ModerationLogSubject.Moderator, moderatorUserId),
                    token);
                return Result.Success(moderatorUserId);
            },
            cancellationToken);
    }
}

/// <summary>Ends a moderator's role; their next request to the panel is refused.</summary>
public sealed class RemoveModeratorUseCase(
    IModeratorRepository moderators,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid moderatorUserId,
        Guid administratorUserId,
        CancellationToken cancellationToken = default)
    {
        if (moderatorUserId == Guid.Empty || administratorUserId == Guid.Empty)
            return Result.Failure(ModeratorErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                if (!await moderators.RemoveAsync(moderatorUserId, token))
                    return Result.Failure(ModeratorErrors.NotFound);

                await log.AppendAsync(
                    ModerationLogEntries.Create(timeProvider.GetUtcNow(), administratorUserId, ModerationLogAction.ModeratorRemoved, ModerationLogSubject.Moderator, moderatorUserId),
                    token);
                return Result.Success();
            },
            cancellationToken);
    }
}

public static class ModeratorErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("moderation.moderator.invalid_request", "Enter the moderator's email address in international format.");

    public static Error AccountNotFound { get; } =
        Error.NotFound("moderation.moderator.account_not_found", "No account has signed in with this email address yet.");

    public static Error AlreadyModerator { get; } =
        Error.Conflict("moderation.moderator.already_moderator", "This account is already a moderator.");

    public static Error NotFound { get; } =
        Error.NotFound("moderation.moderator.not_found", "This account is not a moderator added from the panel.");
}
