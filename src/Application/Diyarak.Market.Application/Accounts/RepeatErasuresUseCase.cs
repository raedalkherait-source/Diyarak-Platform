using Diyarak.Market.Application.Agencies;

namespace Diyarak.Market.Application.Accounts;

/// <summary>Finds accounts that were deleted, and came back with a restored backup (ADR-0164).</summary>
public interface IReturnedAccountQuery
{
    public Task<IReadOnlyList<Guid>> ListAsync(int take, CancellationToken cancellationToken = default);
}

public sealed record RepeatedErasures(int Erased, int Failed);

/// <summary>
/// Deletes again the accounts that a restored backup brought back (ADR-0164). Such an owner had closed
/// their agency before deleting the account, so an agency that came back with it is closed again.
/// </summary>
public sealed class RepeatErasuresUseCase(
    IReturnedAccountQuery returned,
    IAgencyRepository agencies,
    IAgencyClosureStore closures,
    DeleteAccountUseCase deleteAccount)
{
    public async Task<RepeatedErasures> ExecuteAsync(int maximumAccounts, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumAccounts);

        int erased = 0, failed = 0;
        foreach (Guid userId in await returned.ListAsync(maximumAccounts, cancellationToken))
        {
            // A change at the same moment makes either step fail; the next run repeats them.
            if (await agencies.FindByOwnerAsync(userId, cancellationToken) is { } agency)
                await closures.TryCloseAsync(agency.Id, agency.Version, cancellationToken);

            if ((await deleteAccount.ExecuteAsync(userId, cancellationToken)).IsSuccess)
                erased++;
            else
                failed++;
        }

        return new RepeatedErasures(erased, failed);
    }
}
