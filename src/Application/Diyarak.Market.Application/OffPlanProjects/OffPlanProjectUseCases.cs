using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.OffPlanProjects;

public interface IOffPlanProjectRepository
{
    public Task<OffPlanProject?> FindByIdAsync(Guid projectId, CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<OffPlanProject>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<OffPlanProject>> ListPublishedAsync(int offset, int take, string? governorate, Guid? agencyId = null, CancellationToken cancellationToken = default);

    /// <summary>Adds it, and returns <see langword="false"/> when its identifier is in use already.</summary>
    public Task<bool> TryAddAsync(OffPlanProject project, CancellationToken cancellationToken = default);

    public Task<bool> TrySaveAsync(OffPlanProject project, long expectedVersion, CancellationToken cancellationToken = default);

    /// <summary>Deletes it with its reports and photos, and queues the files of the photos. Run it inside a transaction.</summary>
    /// <returns>The storage keys of these files.</returns>
    public Task<IReadOnlyList<string>> DeleteAsync(Guid projectId, CancellationToken cancellationToken = default);
}

public static class OffPlanProjectErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("market.offplan.invalid_request", "The project details are invalid.");

    public static Error NotFound { get; } =
        Error.NotFound("market.offplan.not_found", "The off-plan project does not exist.");

    public static Error NotAnAgency { get; } =
        Error.Validation("market.offplan.not_an_agency", "Only agencies can manage off-plan projects.");

    public static Error ConcurrentModification { get; } =
        Error.Conflict("market.offplan.concurrent_modification", "The project changed meanwhile; reload and try again.");

    public static Error IdentifierTaken { get; } =
        Error.Conflict("market.offplan.identifier_taken", "A project with this identifier already exists.");

    public static Error Suspended { get; } =
        Error.Conflict("market.offplan.suspended", "Moderators took the project down, so it cannot be deleted.");

    public static Error AgencySuspended { get; } =
        Error.Conflict("market.offplan.agency_suspended", "Moderators took the agency down.");

    public static Error InvalidTransition { get; } =
        Error.Conflict("market.offplan.invalid_transition", "This action is not possible in the project's current state.");
}

public sealed record SaveOffPlanProjectCommand(
    string Name,
    string? Description,
    string Governorate,
    string District,
    ConstructionStatus ConstructionStatus,
    int TotalUnits,
    decimal? MinPriceUsd,
    decimal? MaxPriceUsd,
    DateOnly? ExpectedCompletion);

public sealed class CreateOffPlanProjectUseCase(IAgencyRepository agencies, IOffPlanProjectRepository projects, TimeProvider timeProvider)
{
    // The caller may choose the identifier, so that sending a project again does not add another (ADR-0147).
    public async Task<Result<OffPlanProject>> ExecuteAsync(Guid actorUserId, SaveOffPlanProjectCommand command, Guid? projectId = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (actorUserId == Guid.Empty || projectId == Guid.Empty)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidRequest);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.NotAnAgency);

        if (!KnownGovernorate.Includes(command.Governorate))
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidRequest);

        try
        {
            OffPlanProject project = OffPlanProject.Create(
                projectId ?? Guid.NewGuid(),
                agency.Id,
                command.Name,
                command.Description,
                command.Governorate,
                command.District,
                command.ConstructionStatus,
                command.TotalUnits,
                command.MinPriceUsd,
                command.MaxPriceUsd,
                command.ExpectedCompletion,
                timeProvider.GetUtcNow());

            return await projects.TryAddAsync(project, cancellationToken)
                ? Result.Success(project)
                : Result.Failure<OffPlanProject>(OffPlanProjectErrors.IdentifierTaken);
        }
        catch (ArgumentException)
        {
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidRequest);
        }
    }
}

public sealed class UpdateOffPlanProjectUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    ProjectReviewPolicy review,
    TimeProvider timeProvider)
{
    public async Task<Result<OffPlanProject>> ExecuteAsync(Guid actorUserId, Guid projectId, long expectedVersion, SaveOffPlanProjectCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (actorUserId == Guid.Empty)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidRequest);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.NotAnAgency);

        OffPlanProject? project = await projects.FindByIdAsync(projectId, cancellationToken);
        if (project is null || project.AgencyId != agency.Id)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.NotFound);

        if (project.Version != expectedVersion)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.ConcurrentModification);

        if (!KnownGovernorate.Includes(command.Governorate))
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidRequest);

        try
        {
            project.Update(
                command.Name,
                command.Description,
                command.Governorate,
                command.District,
                command.ConstructionStatus,
                command.TotalUnits,
                command.MinPriceUsd,
                command.MaxPriceUsd,
                command.ExpectedCompletion,
                review.NotesChanges ? timeProvider.GetUtcNow() : null);
        }
        catch (ArgumentException)
        {
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidRequest);
        }

        return await projects.TrySaveAsync(project, expectedVersion, cancellationToken)
            ? Result.Success(project)
            : Result.Failure<OffPlanProject>(OffPlanProjectErrors.ConcurrentModification);
    }
}

/// <summary>
/// Publishes a project, or sends it to moderators first (ADR-0193); and takes it back, from the public or
/// from the moderators.
/// </summary>
public sealed class PublishOffPlanProjectUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    ProjectReviewPolicy review,
    TimeProvider timeProvider,
    IPublishingStopStore? stops = null,
    IProjectPhotoCopyStore? copies = null)
{
    public async Task<Result<OffPlanProject>> ExecuteAsync(Guid actorUserId, Guid projectId, long expectedVersion, bool publish, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidRequest);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.NotAnAgency);

        OffPlanProject? project = await projects.FindByIdAsync(projectId, cancellationToken);
        if (project is null || project.AgencyId != agency.Id)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.NotFound);

        if (project.Version != expectedVersion)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.ConcurrentModification);

        // Visitors would not see it (ADR-0196).
        if (publish && agency.IsSuspended)
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.AgencySuspended);

        if (publish && stops is not null && await stops.FindAsync(actorUserId, cancellationToken) is not null)
            return Result.Failure<OffPlanProject>(PublishingStopErrors.Stopped);

        try
        {
            if (!publish && project.IsAwaitingApproval)
                project.WithdrawFromReview();
            else if (!publish)
                project.Unpublish();
            else if (review.RequiresReview(agency, project, await projects.ListByAgencyAsync(agency.Id, cancellationToken)) ||
                (!project.WasPublished && stops is not null && await stops.UsesStoppedNumberAsync(actorUserId, cancellationToken)) ||
                (!project.WasPublished && copies is not null && (await copies.ListStoppedAsync([projectId], cancellationToken)).Count > 0))
                project.SubmitForReview(timeProvider.GetUtcNow());
            else
                project.Publish();
        }
        catch (InvalidOperationException)
        {
            return Result.Failure<OffPlanProject>(OffPlanProjectErrors.InvalidTransition);
        }

        return await projects.TrySaveAsync(project, expectedVersion, cancellationToken)
            ? Result.Success(project)
            : Result.Failure<OffPlanProject>(OffPlanProjectErrors.ConcurrentModification);
    }
}

public sealed class DeleteOffPlanProjectUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    IMarketTransactionRunner transactionRunner,
    PhotoFileRemover fileRemover)
{
    public async Task<Result> ExecuteAsync(Guid actorUserId, Guid projectId, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
            return Result.Failure(OffPlanProjectErrors.InvalidRequest);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure(OffPlanProjectErrors.NotAnAgency);

        OffPlanProject? project = await projects.FindByIdAsync(projectId, cancellationToken);
        if (project is null || project.AgencyId != agency.Id)
            return Result.Failure(OffPlanProjectErrors.NotFound);

        if (project.IsPublished)
            return Result.Failure(OffPlanProjectErrors.InvalidTransition);

        // Deleting it would drop the moderators' decision, and the same project could be added again.
        if (project.SuspensionReason is not null)
            return Result.Failure(OffPlanProjectErrors.Suspended);

        Result<IReadOnlyList<string>> files = await transactionRunner.ExecuteAsync(
            async token => Result.Success(await projects.DeleteAsync(projectId, token)),
            cancellationToken);
        if (!files.IsSuccess)
            return Result.Failure(files.Error);

        await fileRemover.RemoveAsync(files.Value);
        return Result.Success();
    }
}

/// <summary>The agency of a suspended project says that it is corrected, and asks moderators to look again (ADR-0192).</summary>
public sealed class RequestProjectReviewUseCase(IAgencyRepository agencies, IOffPlanProjectRepository projects, TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(Guid actorUserId, Guid projectId, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
            return Result.Failure(OffPlanProjectErrors.InvalidRequest);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure(OffPlanProjectErrors.NotAnAgency);

        OffPlanProject? project = await projects.FindByIdAsync(projectId, cancellationToken);
        if (project is null || project.AgencyId != agency.Id)
            return Result.Failure(OffPlanProjectErrors.NotFound);

        if (project.SuspensionReason is null)
            return Result.Failure(OffPlanProjectErrors.InvalidTransition);

        if (project.ReviewRequestedAt is not null)
            return Result.Success();

        long expectedVersion = project.Version;
        project.RequestReview(timeProvider.GetUtcNow());
        return await projects.TrySaveAsync(project, expectedVersion, cancellationToken)
            ? Result.Success()
            : Result.Failure(OffPlanProjectErrors.ConcurrentModification);
    }
}

/// <param name="Project">The project.</param>
/// <param name="NeedsReview">Whether publishing it now would send it to moderators first (ADR-0193).</param>
/// <param name="Photos">Its photos in order; the first is the cover.</param>
public sealed record MyOffPlanProject(OffPlanProject Project, bool NeedsReview, IReadOnlyList<ListingPhoto> Photos);

public sealed class ListMyOffPlanProjectsUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    ProjectReviewPolicy review,
    IProjectPhotoRepository photos)
{
    public async Task<Result<IReadOnlyList<MyOffPlanProject>>> ExecuteAsync(Guid actorUserId, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
            return Result.Failure<IReadOnlyList<MyOffPlanProject>>(OffPlanProjectErrors.InvalidRequest);

        Agency? agency = await agencies.FindByOwnerAsync(actorUserId, cancellationToken);
        if (agency is null)
            return Result.Failure<IReadOnlyList<MyOffPlanProject>>(OffPlanProjectErrors.NotAnAgency);

        IReadOnlyList<OffPlanProject> list = await projects.ListByAgencyAsync(agency.Id, cancellationToken);
        IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>> photoMap = await photos.ListByListingsAsync([.. list.Select(project => project.Id)], cancellationToken);
        return Result.Success<IReadOnlyList<MyOffPlanProject>>(
            [.. list.Select(project => new MyOffPlanProject(project, review.RequiresReview(agency, project, list), photoMap.GetValueOrDefault(project.Id, [])))]);
    }
}

public sealed record PublicOffPlanProjectPage(IReadOnlyList<PublicOffPlanProjectItem> Items, bool HasMore);

public sealed record PublicOffPlanProjectItem(OffPlanProject Project, Agency Agency, IReadOnlyList<ListingPhoto> Photos);

public sealed class ListPublicOffPlanProjectsUseCase(IOffPlanProjectRepository projects, IAgencyRepository agencies, IProjectPhotoRepository photos)
{
    public const int PageSize = 24;

    /// <param name="page">From 1.</param>
    /// <param name="governorate">Only projects there, or null.</param>
    /// <param name="agencyId">Only projects of this agency, for its page (ADR-0210), or null.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    public async Task<Result<PublicOffPlanProjectPage>> ExecuteAsync(int page, string? governorate, Guid? agencyId = null, CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > 100)
            return Result.Failure<PublicOffPlanProjectPage>(OffPlanProjectErrors.InvalidRequest);

        IReadOnlyList<OffPlanProject> found = await projects.ListPublishedAsync(
            (page - 1) * PageSize,
            PageSize + 1,
            governorate,
            agencyId,
            cancellationToken);

        OffPlanProject[] items = [.. found.Take(PageSize)];

        IReadOnlyDictionary<Guid, Agency> agencyMap = items.Length > 0
            ? await agencies.FindByIdsAsync([.. items.Select(p => p.AgencyId).Distinct()], cancellationToken)
            : new Dictionary<Guid, Agency>();

        IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>> photoMap = await photos.ListByListingsAsync([.. items.Select(p => p.Id)], cancellationToken);

        PublicOffPlanProjectItem[] result = [.. items
            .Where(p => agencyMap.TryGetValue(p.AgencyId, out Agency? agency) && agency.IsPublic)
            .Select(p => new PublicOffPlanProjectItem(p, agencyMap[p.AgencyId], photoMap.GetValueOrDefault(p.Id, [])))];

        return Result.Success(new PublicOffPlanProjectPage(result, found.Count > PageSize));
    }
}

public sealed class GetPublicOffPlanProjectUseCase(IOffPlanProjectRepository projects, IAgencyRepository agencies, IProjectPhotoRepository photos)
{
    public async Task<Result<PublicOffPlanProjectItem>> ExecuteAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty)
            return Result.Failure<PublicOffPlanProjectItem>(OffPlanProjectErrors.InvalidRequest);

        OffPlanProject? project = await projects.FindByIdAsync(projectId, cancellationToken);
        if (project is null || !project.IsPublished)
            return Result.Failure<PublicOffPlanProjectItem>(OffPlanProjectErrors.NotFound);

        Agency? agency = await agencies.FindByIdAsync(project.AgencyId, cancellationToken);
        if (agency is not { IsPublic: true })
            return Result.Failure<PublicOffPlanProjectItem>(OffPlanProjectErrors.NotFound);

        return Result.Success(new PublicOffPlanProjectItem(project, agency, await photos.ListByListingAsync(projectId, cancellationToken)));
    }
}

/// <summary>
/// Reveals the verified number of the agency behind a published project. Publishing one shows the number
/// on request; the form of the project says so (ADR-0190).
/// </summary>
public sealed class GetOffPlanProjectContactUseCase(
    GetPublicOffPlanProjectUseCase projects,
    IContactPhoneLookup phones,
    NumberRequestCounter? requests = null)
{
    public async Task<Result<PhoneNumber>> ExecuteAsync(Guid projectId, Guid? visitorUserId = null, CancellationToken cancellationToken = default)
    {
        Result<PublicOffPlanProjectItem> project = await projects.ExecuteAsync(projectId, cancellationToken);
        if (!project.IsSuccess)
            return Result.Failure<PhoneNumber>(OffPlanProjectErrors.NotFound);

        PhoneNumber? phone = await phones.FindContactPhoneAsync(project.Value.Agency.OwnerUserId, cancellationToken);

        if (phone is null)
            return Result.Failure<PhoneNumber>(OffPlanProjectErrors.NotFound);

        if (requests is not null)
            await requests.CountAsync(projectId, project.Value.Agency.OwnerUserId, visitorUserId, cancellationToken);

        return Result.Success(phone);
    }
}
