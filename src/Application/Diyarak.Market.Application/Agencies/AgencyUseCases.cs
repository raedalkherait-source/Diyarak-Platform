using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Agencies;

public interface IAgencyRepository
{
    public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default);

    public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default);

    /// <summary>Agencies of the given publishers, keyed by owner (for listing pages), only those that visitors see.</summary>
    public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default);

    public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when the owner already has an agency.</returns>
    public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default);

    public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default);
}

public static class AgencyErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("market.agency.invalid_request", "The agency details are invalid.");

    public static Error NotFound { get; } =
        Error.NotFound("market.agency.not_found", "The agency does not exist.");

    public static Error ConcurrentModification { get; } =
        Error.Conflict("market.agency.concurrent_modification", "The agency changed meanwhile; reload and try again.");

    public static Error Suspended { get; } =
        Error.Conflict("market.agency.suspended", "Moderators took the agency down.");

    public static Error NotSuspended { get; } =
        Error.Conflict("market.agency.not_suspended", "Moderators did not take the agency down.");

    public static Error NameTaken { get; } =
        Error.Conflict("market.agency.name_taken", "A verified agency has this name.");

    public static Error InvalidTransition { get; } =
        Error.Conflict("market.agency.invalid_transition", "This verification step is not possible in the agency's current state.");
}

public sealed record SaveAgencyCommand(string Name, string? Description, string? Governorate, string City, long? ExpectedVersion);

/// <summary>Creates the actor's agency, or updates it when <see cref="SaveAgencyCommand.ExpectedVersion"/> is given.</summary>
public sealed class SaveMyAgencyUseCase(
    IAgencyRepository agencies,
    IAgencyNameQuery names,
    IMarketTransactionRunner transactionRunner,
    AgencyReviewPolicy review,
    TimeProvider timeProvider,
    IPublishingStopStore? stops = null)
{
    public async Task<Result<Agency>> ExecuteAsync(Guid actorUserId, SaveAgencyCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (actorUserId == Guid.Empty ||
            (command.Governorate is { Length: > 0 } && !KnownGovernorate.Includes(command.Governorate)))
        {
            return Result.Failure<Agency>(AgencyErrors.InvalidRequest);
        }

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Agency? existing = await agencies.FindByOwnerAsync(actorUserId, token);

                try
                {
                    if (existing is null)
                    {
                        if (command.ExpectedVersion is not null)
                            return Result.Failure<Agency>(AgencyErrors.NotFound);

                        // Visitors see a new agency at once (ADR-0310).
                        if (stops is not null && await stops.FindAsync(actorUserId, token) is not null)
                            return Result.Failure<Agency>(PublishingStopErrors.Stopped);

                        Agency created = Agency.Create(Guid.NewGuid(), actorUserId, command.Name, command.Description, command.Governorate, command.City);
                        if (await IsTakenAsync(created, token))
                            return Result.Failure<Agency>(AgencyErrors.NameTaken);

                        if (review.HoldsNewNames || (stops is not null && await stops.UsesStoppedNumberAsync(actorUserId, token)))
                            created.HoldForApproval(timeProvider.GetUtcNow());

                        return await agencies.TryAddAsync(created, token)
                            ? Result.Success(created)
                            : Result.Failure<Agency>(AgencyErrors.ConcurrentModification);
                    }

                    if (command.ExpectedVersion != existing.Version)
                        return Result.Failure<Agency>(AgencyErrors.ConcurrentModification);

                    string previousName = existing.Name;
                    string previousKey = AgencyName.Key(previousName);
                    existing.UpdateProfile(command.Name, command.Description, command.Governorate, command.City);

                    // An agency that has the name already can still correct its other details.
                    if (AgencyName.Key(existing.Name) != previousKey && await IsTakenAsync(existing, token))
                        return Result.Failure<Agency>(AgencyErrors.NameTaken);

                    if (review.HoldsNewNames && existing.Name != previousName)
                        existing.HoldForApproval(timeProvider.GetUtcNow());
                }
                catch (ArgumentException)
                {
                    return Result.Failure<Agency>(AgencyErrors.InvalidRequest);
                }

                return await agencies.TrySaveAsync(existing, existing.Version, token)
                    ? Result.Success(existing)
                    : Result.Failure<Agency>(AgencyErrors.ConcurrentModification);
            },
            cancellationToken);
    }

    /// <summary>Whether a verified agency has the name, in any spelling (ADR-0197).</summary>
    private async Task<bool> IsTakenAsync(Agency agency, CancellationToken cancellationToken)
    {
        string key = AgencyName.Key(agency.Name);
        return key.Length > 0 && (await names.ListAsync(verifiedOnly: true, cancellationToken))
            .Any(other => other.Id != agency.Id && AgencyName.Key(other.Name) == key);
    }
}

public sealed class GetMyAgencyUseCase(IAgencyRepository agencies)
{
    public async Task<Result<Agency>> ExecuteAsync(Guid actorUserId, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
            return Result.Failure<Agency>(AgencyErrors.InvalidRequest);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        return agency is null ? Result.Failure<Agency>(AgencyErrors.NotFound) : Result.Success(agency);
    }
}

public sealed class RequestAgencyVerificationUseCase(IAgencyRepository agencies)
{
    public async Task<Result<Agency>> ExecuteAsync(Guid actorUserId, string registrationNumber, long expectedVersion, CancellationToken cancellationToken = default)
    {
        Agency? agency = actorUserId == Guid.Empty ? null : await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure<Agency>(AgencyErrors.NotFound);

        if (agency.Version != expectedVersion)
            return Result.Failure<Agency>(AgencyErrors.ConcurrentModification);

        try
        {
            agency.RequestVerification(registrationNumber);
        }
        catch (ArgumentException)
        {
            return Result.Failure<Agency>(AgencyErrors.InvalidRequest);
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<Agency>(AgencyErrors.InvalidTransition);
        }

        return await agencies.TrySaveAsync(agency, expectedVersion, cancellationToken)
            ? Result.Success(agency)
            : Result.Failure<Agency>(AgencyErrors.ConcurrentModification);
    }
}

/// <summary>The owner of a suspended agency says that it is corrected, and asks moderators to look again (ADR-0196).</summary>
public sealed class RequestAgencyReviewUseCase(IAgencyRepository agencies, TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(Guid actorUserId, CancellationToken cancellationToken = default)
    {
        Agency? agency = actorUserId == Guid.Empty ? null : await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure(AgencyErrors.NotFound);

        if (!agency.IsSuspended)
            return Result.Failure(AgencyErrors.NotSuspended);

        if (agency.ReviewRequestedAt is not null)
            return Result.Success();

        long expectedVersion = agency.Version;
        agency.RequestReview(timeProvider.GetUtcNow());
        return await agencies.TrySaveAsync(agency, expectedVersion, cancellationToken)
            ? Result.Success()
            : Result.Failure(AgencyErrors.ConcurrentModification);
    }
}

public enum AgencyVerificationDecision
{
    Verify = 1,
    Reject = 2,
}

/// <summary>Moderators verify or reject a pending agency (authorization is enforced by the host).</summary>
public sealed class DecideAgencyVerificationUseCase(
    IAgencyRepository agencies,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    public async Task<Result<Agency>> ExecuteAsync(
        Guid agencyId,
        Guid moderatorUserId,
        AgencyVerificationDecision decision,
        string? note,
        CancellationToken cancellationToken = default)
    {
        if (moderatorUserId == Guid.Empty || !Enum.IsDefined(decision))
            return Result.Failure<Agency>(AgencyErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Agency? agency = agencyId == Guid.Empty ? null : await agencies.FindByIdAsync(agencyId, token);
                if (agency is null)
                    return Result.Failure<Agency>(AgencyErrors.NotFound);

                long version = agency.Version;
                DateTimeOffset now = timeProvider.GetUtcNow();

                try
                {
                    if (decision == AgencyVerificationDecision.Verify)
                        agency.Verify(now);
                    else
                        agency.Reject(note ?? string.Empty);
                }
                catch (ArgumentException)
                {
                    return Result.Failure<Agency>(AgencyErrors.InvalidRequest);
                }
                catch (InvalidOperationException)
                {
                    return Result.Failure<Agency>(AgencyErrors.InvalidTransition);
                }

                if (!await agencies.TrySaveAsync(agency, version, token))
                    return Result.Failure<Agency>(AgencyErrors.ConcurrentModification);

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        now,
                        moderatorUserId,
                        decision == AgencyVerificationDecision.Verify ? ModerationLogAction.AgencyVerified : ModerationLogAction.AgencyRejected,
                        ModerationLogSubject.Agency,
                        agency.Id,
                        decision == AgencyVerificationDecision.Reject ? note : null),
                    token);
                await notices.RecordAsync(
                    agency.Id,
                    decision == AgencyVerificationDecision.Verify ? OwnerNoticeKind.AgencyVerified : OwnerNoticeKind.AgencyRejected,
                    now,
                    token);
                return Result.Success(agency);
            },
            cancellationToken);
    }
}

public sealed record PublicAgencyPage(Agency Agency, IReadOnlyList<PublishedListingProjection> Listings, bool HasMore);

/// <summary>An agency's public page with its published listings, newest first.</summary>
public sealed class GetPublicAgencyUseCase(IAgencyRepository agencies, IPublishedListingQuery listings, Photos.IListingPhotoRepository photos)
{
    public const int PageSize = 24;

    public async Task<Result<PublicAgencyPage>> ExecuteAsync(Guid agencyId, int page, CancellationToken cancellationToken = default)
    {
        if (agencyId == Guid.Empty || page is < 1 or > 100)
            return Result.Failure<PublicAgencyPage>(AgencyErrors.InvalidRequest);

        Agency? agency = await agencies.FindByIdAsync(agencyId, cancellationToken);
        if (agency is not { IsPublic: true })
            return Result.Failure<PublicAgencyPage>(AgencyErrors.NotFound);

        IReadOnlyList<PublishedListingProjection> found = await listings.ListPageAsync(
            (page - 1) * PageSize,
            PageSize + 1,
            new PublishedListingSearchCriteria { PublisherUserId = agency.OwnerUserId },
            cancellationToken);

        PublishedListingProjection[] items = [.. found.Take(PageSize)];
        if (items.Length > 0)
        {
            IReadOnlyDictionary<Guid, IReadOnlyList<Diyarak.Market.Listing.ListingPhoto>> byListing =
                await photos.ListByListingsAsync([.. items.Select(item => item.Listing.Id)], cancellationToken);
            items = [.. items.Select(item => byListing.TryGetValue(item.Listing.Id, out var listingPhotos) ? item with { Photos = listingPhotos } : item)];
        }

        return Result.Success(new PublicAgencyPage(agency, items, found.Count > PageSize));
    }
}
