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
    private readonly IListingPhotoStorage _storage;

    public DeleteAccountUseCase(
        IAccountErasureStore erasure,
        IListingPhotoStorage storage)
    {
        ArgumentNullException.ThrowIfNull(erasure);
        ArgumentNullException.ThrowIfNull(storage);

        _erasure = erasure;
        _storage = storage;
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

        // Binaries are removed only after the rows are gone, so a failure here leaves unreachable
        // files rather than rows pointing at missing files. The account is already deleted and
        // cannot be deleted again, so every file is attempted, even after a cancelled request or
        // a storage error on another file, and the caller is told the deletion succeeded.
        foreach (string key in erasure.PhotoStorageKeys)
        {
            try
            {
                await _storage.DeleteAsync(key, CancellationToken.None);
            }
            catch (IOException)
            {
                // Unreachable file: no row refers to it any more.
            }
            catch (UnauthorizedAccessException)
            {
                // Unreachable file: no row refers to it any more.
            }
        }

        return Result.Success();
    }
}
