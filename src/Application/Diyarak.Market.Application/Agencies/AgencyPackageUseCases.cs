using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Agencies;

public interface IAgencyPackageRepository
{
    public Task<AgencyPackage?> FindByIdAsync(Guid packageId, CancellationToken cancellationToken = default);

    /// <summary>The package that counts: of the active ones, the one with the largest quota, and then the one that ends last (ADR-0182).</summary>
    public Task<AgencyPackage?> FindActiveByAgencyAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<AgencyPackage>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default);

    /// <summary>Adds it, and returns <see langword="false"/> when its identifier is in use already.</summary>
    public Task<bool> TryAddAsync(AgencyPackage package, CancellationToken cancellationToken = default);

    public Task<bool> TrySaveAsync(AgencyPackage package, CancellationToken cancellationToken = default);
}

/// <summary>Counts Published + Paused listings per publisher, used for quota enforcement.</summary>
public interface IActiveListingCounter
{
    public Task<int> CountActiveByPublisherAsync(Guid publisherUserId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The same count, for a transaction that adds to it: the publisher's other transactions that ask
    /// for it wait until this one ends (ADR-0133).
    /// </summary>
    public Task<int> HoldAndCountActiveAsync(Guid publisherUserId, CancellationToken cancellationToken = default);
}

public static class AgencyPackageErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("market.agency_package.invalid_request", "The package details are invalid.");

    public static Error AgencyNotFound { get; } =
        Error.NotFound("market.agency_package.agency_not_found", "The agency does not exist.");

    public static Error PackageNotFound { get; } =
        Error.NotFound("market.agency_package.not_found", "The package does not exist.");

    public static Error IdentifierTaken { get; } =
        Error.Conflict("market.agency_package.identifier_taken", "A package with this identifier already exists.");

    public static Error AlreadyRevoked { get; } =
        Error.Conflict("market.agency_package.already_revoked", "The package is already revoked.");
}

/// <summary>Moderators assign a listing-quota package to an agency.</summary>
public sealed class AssignAgencyPackageUseCase(
    IAgencyRepository agencies,
    IAgencyPackageRepository packages,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    // The caller may choose the identifier, so that sending a package again does not add another (ADR-0147).
    public async Task<Result<AgencyPackage>> ExecuteAsync(
        Guid agencyId, Guid moderatorUserId, int listingQuota, int durationDays, string? note,
        Guid? packageId = null, CancellationToken cancellationToken = default)
    {
        if (agencyId == Guid.Empty || moderatorUserId == Guid.Empty || listingQuota <= 0 || durationDays <= 0 || durationDays > 365 || packageId == Guid.Empty)
            return Result.Failure<AgencyPackage>(AgencyPackageErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Agency? agency = await agencies.FindByIdAsync(agencyId, token);
                if (agency is null)
                    return Result.Failure<AgencyPackage>(AgencyPackageErrors.AgencyNotFound);

                DateTimeOffset now = timeProvider.GetUtcNow();
                AgencyPackage package;

                try
                {
                    package = AgencyPackage.Create(
                        packageId ?? Guid.NewGuid(), agencyId, listingQuota,
                        now.AddDays(durationDays), note, now);
                }
                catch (ArgumentException)
                {
                    return Result.Failure<AgencyPackage>(AgencyPackageErrors.InvalidRequest);
                }

                if (!await packages.TryAddAsync(package, token))
                    return Result.Failure<AgencyPackage>(AgencyPackageErrors.IdentifierTaken);

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        now, moderatorUserId, ModerationLogAction.AgencyPackageAssigned, ModerationLogSubject.Agency, agencyId, note,
                        string.Create(CultureInfo.InvariantCulture, $"packageId={package.Id}; listingQuota={listingQuota}; durationDays={durationDays}")),
                    token);
                await notices.RecordAsync(package.Id, OwnerNoticeKind.AgencyPackageAssigned, now, token);
                return Result.Success(package);
            },
            cancellationToken);
    }
}

/// <summary>Moderators revoke a package early.</summary>
public sealed class RevokeAgencyPackageUseCase(
    IAgencyPackageRepository packages,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    /// <summary>
    /// Revokes <paramref name="packageId"/> only when it belongs to <paramref name="agencyId"/>;
    /// a package of another agency is reported as not found.
    /// </summary>
    public async Task<Result> ExecuteAsync(Guid agencyId, Guid packageId, Guid moderatorUserId, CancellationToken cancellationToken = default)
    {
        if (agencyId == Guid.Empty || packageId == Guid.Empty || moderatorUserId == Guid.Empty)
            return Result.Failure(AgencyPackageErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                AgencyPackage? package = await packages.FindByIdAsync(packageId, token);
                if (package is null || package.AgencyId != agencyId)
                    return Result.Failure(AgencyPackageErrors.PackageNotFound);

                DateTimeOffset now = timeProvider.GetUtcNow();
                bool wasActive = package.IsActive(now);
                try
                {
                    package.Revoke(now);
                }
                catch (InvalidOperationException)
                {
                    return Result.Failure(AgencyPackageErrors.AlreadyRevoked);
                }

                if (!await packages.TrySaveAsync(package, token))
                    return Result.Failure(AgencyPackageErrors.PackageNotFound);

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        now, moderatorUserId, ModerationLogAction.AgencyPackageRevoked, ModerationLogSubject.Agency, agencyId,
                        details: string.Create(CultureInfo.InvariantCulture, $"packageId={package.Id}")),
                    token);

                // Revoking an expired package changes nothing for the owner, so there is nothing to tell.
                if (wasActive)
                    await notices.RecordAsync(package.Id, OwnerNoticeKind.AgencyPackageRevoked, now, token);

                return Result.Success();
            },
            cancellationToken);
    }
}

/// <summary>Returns the user's effective listing quota: active package quota, or the free default.</summary>
public sealed class GetListingQuotaUseCase(
    IAgencyRepository agencies,
    IAgencyPackageRepository packages,
    IActiveListingCounter counter,
    TimeProvider timeProvider)
{
    public async Task<ListingQuotaInfo> ExecuteAsync(Guid actorUserId, CancellationToken cancellationToken = default)
    {
        int activeCount = await counter.CountActiveByPublisherAsync(actorUserId, cancellationToken);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return new ListingQuotaInfo(AgencyPackage.DefaultFreeQuota, activeCount, null);

        AgencyPackage? activePackage = await packages.FindActiveByAgencyAsync(agency.Id, timeProvider.GetUtcNow(), cancellationToken);
        int quota = activePackage?.ListingQuota ?? AgencyPackage.DefaultFreeQuota;

        return new ListingQuotaInfo(quota, activeCount, activePackage);
    }
}

public sealed record ListingQuotaInfo(int Quota, int ActiveListings, AgencyPackage? ActivePackage)
{
    public int Remaining => Math.Max(0, Quota - ActiveListings);
    public bool CanPublish => ActiveListings < Quota;
}
