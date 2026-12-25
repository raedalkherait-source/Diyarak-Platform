using Diyarak.Market.Application.Photos;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Accounts;

public enum AccountErasureStatus
{
    Erased = 1,

    /// <summary>The user owns an agency, which has to be closed before the account can go.</summary>
    AgencyOwned = 2,

    /// <summary>Some of the user's data changed while it was being erased; nothing was removed.</summary>
    ConcurrentModification = 3,
}

/// <param name="Status">Whether the data was erased, and if not, why.</param>
/// <param name="PhotoStorageKeys">Storage keys of the photo binaries whose rows were removed.</param>
public sealed record AccountErasure(
    AccountErasureStatus Status,
    IReadOnlyList<string> PhotoStorageKeys);

/// <summary>
/// Removes, in one atomic step, every row that belongs to or identifies a user: the phone
/// account, sessions, token mappings, listings with their photos, statistics and notices, properties,
/// favorites, saved searches, reviews and contractor profile. Payment orders are kept for the
/// accounts but no longer point at the user. Listing reports never recorded the reporter.
/// </summary>
public interface IAccountErasureStore
{
    public Task<AccountErasure> EraseAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}

public static class DeleteAccountErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation(
            "market.account_delete.invalid_request",
            "The user identifier must be valid.");

    public static Error AgencyOwned { get; } =
        Error.Conflict(
            "market.account_delete.agency_owned",
            "The account owns an agency. Close the agency before deleting the account.");

    public static Error ConcurrentModification { get; } =
        Error.Conflict(
            "market.account_delete.concurrent_modification",
            "The account changed while it was being deleted. Try again.");
}

/// <summary>Permanently deletes the signed-in user's account and personal data.</summary>
public sealed class DeleteAccountUseCase
{
    private readonly IAccountErasureStore _erasure;
    private readonly PhotoFileRemover _fileRemover;

    public DeleteAccountUseCase(
        IAccountErasureStore erasure,
        PhotoFileRemover fileRemover)
    {
        ArgumentNullException.ThrowIfNull(erasure);
        ArgumentNullException.ThrowIfNull(fileRemover);

        _erasure = erasure;
        _fileRemover = fileRemover;
    }

    public async Task<Result> ExecuteAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Result.Failure(DeleteAccountErrors.InvalidRequest);

        AccountErasure erasure = await _erasure.EraseAsync(userId, cancellationToken);

        switch (erasure.Status)
        {
            case AccountErasureStatus.AgencyOwned:
                return Result.Failure(DeleteAccountErrors.AgencyOwned);

            case AccountErasureStatus.ConcurrentModification:
                return Result.Failure(DeleteAccountErrors.ConcurrentModification);
        }

        // Files are deleted only after the rows are gone, so no row ever points at a missing file. The
        // account cannot be deleted again, so a file that cannot be deleted now stays queued (ADR-0116).
        await _fileRemover.RemoveAsync(erasure.PhotoStorageKeys);

        return Result.Success();
    }
}
