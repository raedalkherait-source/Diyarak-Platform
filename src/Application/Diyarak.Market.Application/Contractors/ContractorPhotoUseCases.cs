using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Contractors;

/// <summary>Adds a photo to the user's contractor profile, as to a listing (ADR-0215).</summary>
public sealed class UploadContractorPhotoUseCase(
    IContractorRepository contractors,
    IContractorPhotoRepository photos,
    IListingPhotoStorage storage,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider,
    IPhotoFileDeletionStore fileDeletions,
    PhotoFileRemover fileRemover,
    ContractorReviewPolicy review,
    IProfileChangeStore changes,
    IContractorPhotoCopyStore? copies = null)
{
    // The sender chooses requestedId, so that a photo whose answer was lost is not added twice (ADR-0146).
    // The fingerprint is what the sender makes of the photo, to find copies of it (ADR-0313, ADR-0327).
    public async Task<Result<ListingPhoto>> ExecuteAsync(
        Guid contractorId,
        Guid actorUserId,
        Stream content,
        Guid? requestedId = null,
        long? fingerprint = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (requestedId == Guid.Empty)
            return Result.Failure<ListingPhoto>(ListingPhotoErrors.InvalidIdentifier);

        if (!await ContractorPhotoAccess.IsOwnerAsync(contractors, contractorId, actorUserId, cancellationToken))
            return Result.Failure<ListingPhoto>(ContractorErrors.NotFound);

        // A photo that a stopped account had is looked at in every mode, as for listings (ADR-0320).
        bool notes = review.NotesChanges ||
            (fingerprint is { } look && copies is not null && await copies.WasStoppedAsync(look, actorUserId, cancellationToken));

        // Before the photo is added, so that none is ever public without moderators hearing of it (ADR-0208).
        return await PhotoSteps.AddAsync(
            photos, storage, transactionRunner, timeProvider, fileDeletions, fileRemover,
            contractorId,
            ListingPhoto.CreateContractorStorageKey,
            content,
            requestedId,
            notes ? token => changes.NoteContractorPhotosAsync(contractorId, timeProvider.GetUtcNow(), token) : null,
            fingerprint,
            cancellationToken);
    }
}

public sealed class ListContractorPhotosUseCase(IContractorRepository contractors, IContractorPhotoRepository photos)
{
    public async Task<Result<IReadOnlyList<ListingPhoto>>> ExecuteAsync(Guid contractorId, Guid actorUserId, CancellationToken cancellationToken = default) =>
        await ContractorPhotoAccess.IsOwnerAsync(contractors, contractorId, actorUserId, cancellationToken)
            ? Result.Success(await photos.ListByListingAsync(contractorId, cancellationToken))
            : Result.Failure<IReadOnlyList<ListingPhoto>>(ContractorErrors.NotFound);
}

public sealed class DeleteContractorPhotoUseCase(
    IContractorRepository contractors,
    IContractorPhotoRepository photos,
    PhotoFileRemover fileRemover,
    IMarketTransactionRunner transactionRunner)
{
    public async Task<Result> ExecuteAsync(Guid contractorId, Guid photoId, Guid actorUserId, CancellationToken cancellationToken = default) =>
        await ContractorPhotoAccess.IsOwnerAsync(contractors, contractorId, actorUserId, cancellationToken)
            ? await PhotoSteps.DeleteAsync(photos, fileRemover, transactionRunner, contractorId, photoId, cancellationToken)
            : Result.Failure(ContractorErrors.NotFound);
}

/// <summary>Puts a profile's photos in its owner's order; the first becomes the cover.</summary>
public sealed class ReorderContractorPhotosUseCase(
    IContractorRepository contractors,
    IContractorPhotoRepository photos,
    IMarketTransactionRunner transactionRunner)
{
    public async Task<Result> ExecuteAsync(Guid contractorId, Guid actorUserId, IReadOnlyList<Guid>? photoIds, CancellationToken cancellationToken = default)
    {
        if (!ListingPhotoOrder.IsValid(photoIds))
            return Result.Failure(ListingPhotoErrors.InvalidOrder);

        return await ContractorPhotoAccess.IsOwnerAsync(contractors, contractorId, actorUserId, cancellationToken)
            ? await ListingPhotoOrder.ApplyAsync(photos, transactionRunner, contractorId, photoIds, cancellationToken)
            : Result.Failure(ContractorErrors.NotFound);
    }
}

/// <summary>Loads photo content for the owner or a moderator (any status), or for anyone while the profile is published.</summary>
public sealed class GetContractorPhotoContentUseCase(
    IContractorRepository contractors,
    IContractorPhotoRepository photos,
    IListingPhotoStorage storage)
{
    public async Task<Result<ListingPhotoContent>> ExecuteForOwnerAsync(Guid contractorId, Guid photoId, Guid actorUserId, CancellationToken cancellationToken = default) =>
        await ContractorPhotoAccess.IsOwnerAsync(contractors, contractorId, actorUserId, cancellationToken)
            ? await ExecuteForModeratorAsync(contractorId, photoId, cancellationToken)
            : Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound);

    public async Task<Result<ListingPhotoContent>> ExecutePublicAsync(Guid contractorId, Guid photoId, CancellationToken cancellationToken = default) =>
        await contractors.FindByIdAsync(contractorId, cancellationToken) is { IsPublished: true }
            ? await ExecuteForModeratorAsync(contractorId, photoId, cancellationToken)
            : Result.Failure<ListingPhotoContent>(ListingPhotoErrors.PhotoNotFound);

    /// <summary>In any status; the caller has checked the moderator role.</summary>
    public Task<Result<ListingPhotoContent>> ExecuteForModeratorAsync(Guid contractorId, Guid photoId, CancellationToken cancellationToken = default) =>
        PhotoSteps.ReadAsync(photos, storage, contractorId, photoId, cancellationToken);
}

internal static class ContractorPhotoAccess
{
    /// <summary>Whether the profile is the user's. A suspended one can still be corrected.</summary>
    internal static async Task<bool> IsOwnerAsync(IContractorRepository contractors, Guid contractorId, Guid actorUserId, CancellationToken cancellationToken) =>
        actorUserId != Guid.Empty &&
        await contractors.FindByIdAsync(contractorId, cancellationToken) is { } contractor &&
        contractor.OwnerUserId == actorUserId;
}
