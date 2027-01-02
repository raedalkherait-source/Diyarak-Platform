using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.OffPlanProjects;

/// <summary>Adds a photo to a project of the user's agency, as to a listing (ADR-0209).</summary>
public sealed class UploadProjectPhotoUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    IProjectPhotoRepository photos,
    IListingPhotoStorage storage,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider,
    IPhotoFileDeletionStore fileDeletions,
    PhotoFileRemover fileRemover,
    ProjectReviewPolicy review,
    IProfileChangeStore changes,
    IProjectPhotoCopyStore? copies = null)
{
    // The sender chooses requestedId, so that a photo whose answer was lost is not added twice (ADR-0146).
    // The fingerprint is what the sender makes of the photo, to find copies of it (ADR-0313, ADR-0328).
    public async Task<Result<ListingPhoto>> ExecuteAsync(
        Guid projectId,
        Guid actorUserId,
        Stream content,
        Guid? requestedId = null,
        long? fingerprint = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (requestedId == Guid.Empty)
            return Result.Failure<ListingPhoto>(ListingPhotoErrors.InvalidIdentifier);

        if (!await ProjectPhotoAccess.IsOwnerAsync(agencies, projects, projectId, actorUserId, cancellationToken))
            return Result.Failure<ListingPhoto>(OffPlanProjectErrors.NotFound);

        // A photo that a stopped account had is looked at in every mode, as for listings (ADR-0320).
        bool notes = review.NotesChanges ||
            (fingerprint is { } look && copies is not null && await copies.WasStoppedAsync(look, actorUserId, cancellationToken));

        // Before the photo is added, so that none is ever public without moderators hearing of it (ADR-0208).
        return await PhotoSteps.AddAsync(
            photos, storage, transactionRunner, timeProvider, fileDeletions, fileRemover,
            projectId,
            ListingPhoto.CreateProjectStorageKey,
            content,
            requestedId,
            notes ? token => changes.NoteProjectPhotosAsync(projectId, timeProvider.GetUtcNow(), token) : null,
            fingerprint,
            cancellationToken);
    }
}

public sealed class ListProjectPhotosUseCase(IAgencyRepository agencies, IOffPlanProjectRepository projects, IProjectPhotoRepository photos)
{
    public async Task<Result<IReadOnlyList<ListingPhoto>>> ExecuteAsync(Guid projectId, Guid actorUserId, CancellationToken cancellationToken = default) =>
        await ProjectPhotoAccess.IsOwnerAsync(agencies, projects, projectId, actorUserId, cancellationToken)
            ? Result.Success(await photos.ListByListingAsync(projectId, cancellationToken))
            : Result.Failure<IReadOnlyList<ListingPhoto>>(OffPlanProjectErrors.NotFound);
}

public sealed class DeleteProjectPhotoUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    IProjectPhotoRepository photos,
    PhotoFileRemover fileRemover,
    IMarketTransactionRunner transactionRunner)
{
    public async Task<Result> ExecuteAsync(Guid projectId, Guid photoId, Guid actorUserId, CancellationToken cancellationToken = default) =>
        await ProjectPhotoAccess.IsOwnerAsync(agencies, projects, projectId, actorUserId, cancellationToken)
            ? await PhotoSteps.DeleteAsync(photos, fileRemover, transactionRunner, projectId, photoId, cancellationToken)
            : Result.Failure(OffPlanProjectErrors.NotFound);
}

/// <summary>Puts a project's photos in the agency's order; the first becomes the cover.</summary>
public sealed class ReorderProjectPhotosUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    IProjectPhotoRepository photos,
    IMarketTransactionRunner transactionRunner)
{
    public async Task<Result> ExecuteAsync(Guid projectId, Guid actorUserId, IReadOnlyList<Guid>? photoIds, CancellationToken cancellationToken = default)
    {
        if (!ListingPhotoOrder.IsValid(photoIds))
            return Result.Failure(ListingPhotoErrors.InvalidOrder);

        return await ProjectPhotoAccess.IsOwnerAsync(agencies, projects, projectId, actorUserId, cancellationToken)
            ? await ListingPhotoOrder.ApplyAsync(photos, transactionRunner, projectId, photoIds, cancellationToken)
            : Result.Failure(OffPlanProjectErrors.NotFound);
    }
}

/// <summary>Loads photo content for the agency or a moderator (any status), or for anyone while the project is public.</summary>
public sealed class GetProjectPhotoContentUseCase(
    IAgencyRepository agencies,
    IOffPlanProjectRepository projects,
    IProjectPhotoRepository photos,
    IListingPhotoStorage storage)
{
    public async Task<Result<ListingPhotoContent>> ExecuteForOwnerAsync(Guid projectId, Guid photoId, Guid actorUserId, CancellationToken cancellationToken = default) =>
        await ProjectPhotoAccess.IsOwnerAsync(agencies, projects, projectId, actorUserId, cancellationToken)
            ? await ExecuteForModeratorAsync(projectId, photoId, cancellationToken)
            : Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound);

    public async Task<Result<ListingPhotoContent>> ExecutePublicAsync(Guid projectId, Guid photoId, CancellationToken cancellationToken = default)
    {
        OffPlanProject? project = await projects.FindByIdAsync(projectId, cancellationToken);

        return project is { IsPublished: true } && await agencies.FindByIdAsync(project.AgencyId, cancellationToken) is { IsPublic: true }
            ? await ExecuteForModeratorAsync(projectId, photoId, cancellationToken)
            : Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound);
    }

    /// <summary>In any status; the caller has checked the moderator role.</summary>
    public Task<Result<ListingPhotoContent>> ExecuteForModeratorAsync(Guid projectId, Guid photoId, CancellationToken cancellationToken = default) =>
        PhotoSteps.ReadAsync(photos, storage, projectId, photoId, cancellationToken);
}

internal static class ProjectPhotoAccess
{
    /// <summary>Whether the project belongs to the user's agency. A suspended one can still be corrected.</summary>
    internal static async Task<bool> IsOwnerAsync(
        IAgencyRepository agencies,
        IOffPlanProjectRepository projects,
        Guid projectId,
        Guid actorUserId,
        CancellationToken cancellationToken) =>
        actorUserId != Guid.Empty &&
        await agencies.FindByOwnerAsync(actorUserId, cancellationToken) is { } agency &&
        await projects.FindByIdAsync(projectId, cancellationToken) is { } project &&
        project.AgencyId == agency.Id;
}
