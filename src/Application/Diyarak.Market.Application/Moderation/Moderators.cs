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
/// <param name="PhoneNumber">The account's verified phone number.</param>
public sealed record ModeratorItem(Moderator Moderator, string? PhoneNumber);

/// <param name="Configured">Administrators' phone numbers from configuration; they cannot be removed here.</param>
/// <param name="Added">Moderators added from the panel, oldest first.</param>
public sealed record ModeratorList(IReadOnlyList<string> Configured, IReadOnlyList<ModeratorItem> Added);

public interface IModeratorRepository
{
    public Task<bool> IsModeratorAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Moderators added from the panel, oldest first, with their accounts' phone numbers.</summary>
    public Task<IReadOnlyList<ModeratorItem>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>Returns <see langword="false"/> when the account is already a moderator (ADR-0161).</summary>
    public Task<bool> TryAddAsync(Moderator moderator, CancellationToken cancellationToken = default);

    /// <summary>Ends the account's moderator role; false when it had none.</summary>
    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>Finds the account that signed in with a phone number.</summary>
public interface IVerifiedPhoneDirectory
{
    public Task<Guid?> FindUserIdAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default);
}

/// <summary>The moderators listed in configuration, who also manage the others (ADR-0107).</summary>
public interface IConfiguredModerators
{
    /// <summary>E.164 numbers, sorted.</summary>
    public IReadOnlyList<string> PhoneNumbers { get; }

    public bool Contains(PhoneNumber phoneNumber);
}

public sealed class ListModeratorsUseCase(IModeratorRepository moderators, IConfiguredModerators configured)
{
    public async Task<ModeratorList> ExecuteAsync(CancellationToken cancellationToken = default) =>
        new(configured.PhoneNumbers, await moderators.ListAsync(cancellationToken));
}

/// <summary>Makes the account that signed in with a phone number a moderator.</summary>
public sealed class AddModeratorUseCase(
    IModeratorRepository moderators,
    IVerifiedPhoneDirectory directory,
    IConfiguredModerators configured,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public async Task<Result<Guid>> ExecuteAsync(
        string? phoneNumber,
        Guid administratorUserId,
        CancellationToken cancellationToken = default)
    {
        if (administratorUserId == Guid.Empty || !PhoneNumber.TryCreate(phoneNumber, out PhoneNumber? phone))
            return Result.Failure<Guid>(ModeratorErrors.InvalidRequest);

        if (configured.Contains(phone))
            return Result.Failure<Guid>(ModeratorErrors.AlreadyModerator);

        // Binding the role to the account, not the number, ends it with the account: a recycled
        // number signed up again is a different account.
        Guid? userId = await directory.FindUserIdAsync(phone, cancellationToken);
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
        Error.Validation("moderation.moderator.invalid_request", "Enter the moderator's phone number in international format.");

    public static Error AccountNotFound { get; } =
        Error.NotFound("moderation.moderator.account_not_found", "No account has signed in with this phone number yet.");

    public static Error AlreadyModerator { get; } =
        Error.Conflict("moderation.moderator.already_moderator", "This account is already a moderator.");

    public static Error NotFound { get; } =
        Error.NotFound("moderation.moderator.not_found", "This account is not a moderator added from the panel.");
}
