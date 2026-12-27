using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Agencies;

/// <summary>Removes an agency together with everything that only exists through it.</summary>
public interface IAgencyClosureStore
{
    /// <summary>
    /// Deletes, in one atomic step, the agency, its packages, its off-plan projects and the reviews
    /// written about it. The owner's listings belong to the owner, not the agency, and stay.
    /// </summary>
    /// <returns><c>false</c> when the agency no longer has <paramref name="expectedVersion"/>.</returns>
    public Task<bool> TryCloseAsync(
        Guid agencyId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Permanently closes the actor's own agency (ADR-0080). An active package is lost; the portal
/// warns about it before asking for confirmation.
/// </summary>
public sealed class CloseMyAgencyUseCase
{
    private readonly IAgencyRepository _agencies;
    private readonly IAgencyClosureStore _closure;

    public CloseMyAgencyUseCase(
        IAgencyRepository agencies,
        IAgencyClosureStore closure)
    {
        ArgumentNullException.ThrowIfNull(agencies);
        ArgumentNullException.ThrowIfNull(closure);

        _agencies = agencies;
        _closure = closure;
    }

    public async Task<Result> ExecuteAsync(
        Guid actorUserId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty || expectedVersion <= 0)
            return Result.Failure(AgencyErrors.InvalidRequest);

        Agency? agency = await _agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure(AgencyErrors.NotFound);

        if (agency.Version != expectedVersion)
            return Result.Failure(AgencyErrors.ConcurrentModification);

        // Closing it would drop the moderators' decision, and the same agency could be opened again.
        // Deleting the account still removes it.
        if (agency.IsSuspended)
            return Result.Failure(AgencyErrors.Suspended);

        return await _closure.TryCloseAsync(agency.Id, expectedVersion, cancellationToken)
            ? Result.Success()
            : Result.Failure(AgencyErrors.ConcurrentModification);
    }
}
