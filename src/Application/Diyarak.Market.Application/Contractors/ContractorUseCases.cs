using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Contractors;

public interface IContractorRepository
{
    public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default);
    public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Returns <see langword="false"/>, and keeps nothing, when the owner already has a profile. The caller has looked before, but
    /// two requests at the same moment both find nothing (ADR-0160).
    /// </summary>
    public Task<bool> TryAddAsync(Contractor contractor, CancellationToken cancellationToken = default);
    public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the profile, its photos and the reviews about it, together, and returns the files of the photos. Returns
    /// <see langword="null"/>, and deletes nothing, when the profile changed since <paramref name="expectedVersion"/>.
    /// </summary>
    public Task<IReadOnlyList<string>?> TryDeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken = default);
}

public static class ContractorErrors
{
    public static readonly Error InvalidRequest = Error.Validation("market.contractor.invalid_request", "The request is invalid.");
    public static readonly Error NotFound = Error.NotFound("market.contractor.not_found", "Contractor not found.");
    public static readonly Error AlreadyExists = Error.Conflict("market.contractor.already_exists", "You already have a contractor profile.");
    public static readonly Error ConcurrentModification = Error.Conflict("market.contractor.concurrent_modification", "The profile was modified by another request.");
    public static readonly Error Suspended = Error.Conflict("market.contractor.suspended", "Moderators took the profile down.");
    public static readonly Error NotSuspended = Error.Conflict("market.contractor.not_suspended", "Moderators did not take the profile down.");
    public static readonly Error CannotDeletePublished = Error.Validation("market.contractor.cannot_delete_published", "Unpublish the profile before deleting.");
}

public sealed record SaveContractorCommand(
    string Name,
    string? Description,
    string Governorate,
    string? District,
    ContractorSpecialty Specialty,
    string Phone);

public sealed class CreateContractorUseCase(
    IContractorRepository repository,
    TimeProvider timeProvider)
{
    public async Task<Result<Contractor>> ExecuteAsync(
        Guid userId,
        SaveContractorCommand command,
        CancellationToken cancellationToken = default)
    {
        var existing = await repository.FindByOwnerAsync(userId, cancellationToken);
        if (existing is not null)
            return Result.Failure<Contractor>(ContractorErrors.AlreadyExists);

        if (!KnownGovernorate.Includes(command.Governorate))
            return Result.Failure<Contractor>(ContractorErrors.InvalidRequest);

        Contractor contractor;
        try
        {
            contractor = Contractor.Create(
                Guid.NewGuid(), userId,
                command.Name, command.Description,
                command.Governorate, command.District,
                command.Specialty, command.Phone,
                timeProvider.GetUtcNow());
        }
        catch (ArgumentException)
        {
            return Result.Failure<Contractor>(ContractorErrors.InvalidRequest);
        }

        return await repository.TryAddAsync(contractor, cancellationToken)
            ? Result<Contractor>.Success(contractor)
            : Result.Failure<Contractor>(ContractorErrors.AlreadyExists);
    }
}

public sealed class UpdateContractorUseCase(
    IContractorRepository repository,
    ContractorReviewPolicy review,
    TimeProvider timeProvider)
{
    public async Task<Result<Contractor>> ExecuteAsync(
        Guid userId,
        Guid contractorId,
        long expectedVersion,
        SaveContractorCommand command,
        CancellationToken cancellationToken = default)
    {
        var contractor = await repository.FindByIdAsync(contractorId, cancellationToken);
        if (contractor is null || contractor.OwnerUserId != userId)
            return Result.Failure<Contractor>(ContractorErrors.NotFound);

        if (!KnownGovernorate.Includes(command.Governorate))
            return Result.Failure<Contractor>(ContractorErrors.InvalidRequest);

        try
        {
            contractor.Update(
                command.Name, command.Description,
                command.Governorate, command.District,
                command.Specialty, command.Phone,
                review.NotesChanges ? timeProvider.GetUtcNow() : null);
        }
        catch (ArgumentException)
        {
            return Result.Failure<Contractor>(ContractorErrors.InvalidRequest);
        }

        if (!await repository.TrySaveAsync(contractor, expectedVersion, cancellationToken))
            return Result.Failure<Contractor>(ContractorErrors.ConcurrentModification);

        return Result<Contractor>.Success(contractor);
    }
}

/// <summary>
/// Publishes a profile, or sends it to moderators first (ADR-0202); and takes it back, from the public or
/// from the moderators.
/// </summary>
public sealed class ToggleContractorPublishUseCase(
    IContractorRepository repository,
    ContractorReviewPolicy review,
    TimeProvider timeProvider,
    IPublishingStopStore? stops = null,
    IContractorPhotoCopyStore? copies = null)
{
    public async Task<Result<Contractor>> ExecuteAsync(
        Guid userId,
        Guid contractorId,
        long expectedVersion,
        bool publish,
        CancellationToken cancellationToken = default)
    {
        var contractor = await repository.FindByIdAsync(contractorId, cancellationToken);
        if (contractor is null || contractor.OwnerUserId != userId)
            return Result.Failure<Contractor>(ContractorErrors.NotFound);

        if (publish && contractor.SuspensionReason is not null)
            return Result.Failure<Contractor>(ContractorErrors.Suspended);

        if (publish && stops is not null && await stops.FindAsync(userId, cancellationToken) is not null)
            return Result.Failure<Contractor>(PublishingStopErrors.Stopped);

        // Sent already, for example by a second press or from another page.
        if (publish && contractor.IsAwaitingApproval)
            return Result.Failure<Contractor>(ContractorErrors.ConcurrentModification);

        if (!publish && contractor.IsAwaitingApproval)
            contractor.WithdrawFromReview();
        else if (!publish)
            contractor.Unpublish();
        else if (review.RequiresReview(contractor) ||
            (!contractor.WasPublished && stops is not null && await stops.UsesStoppedNumberAsync(userId, cancellationToken)) ||
            (!contractor.WasPublished && copies is not null && (await copies.ListStoppedAsync([contractorId], cancellationToken)).Count > 0))
            contractor.SubmitForReview(timeProvider.GetUtcNow());
        else
            contractor.Publish();

        if (!await repository.TrySaveAsync(contractor, expectedVersion, cancellationToken))
            return Result.Failure<Contractor>(ContractorErrors.ConcurrentModification);

        return Result<Contractor>.Success(contractor);
    }
}

public sealed class DeleteContractorUseCase(IContractorRepository repository, PhotoFileRemover fileRemover)
{
    public async Task<Result> ExecuteAsync(
        Guid userId,
        Guid contractorId,
        CancellationToken cancellationToken = default)
    {
        var contractor = await repository.FindByIdAsync(contractorId, cancellationToken);
        if (contractor is null || contractor.OwnerUserId != userId)
            return Result.Failure(ContractorErrors.NotFound);

        if (contractor.IsPublished)
            return Result.Failure(ContractorErrors.CannotDeletePublished);

        // Deleting it would drop the moderators' decision, and the same profile could be added again.
        if (contractor.SuspensionReason is not null)
            return Result.Failure(ContractorErrors.Suspended);

        // The version guards the check above: a profile published in the meantime is not deleted.
        IReadOnlyList<string>? files = await repository.TryDeleteAsync(contractorId, contractor.Version, cancellationToken);
        if (files is null)
            return Result.Failure(ContractorErrors.ConcurrentModification);

        await fileRemover.RemoveAsync(files);
        return Result.Success();
    }
}

/// <summary>The owner of a suspended profile says that it is corrected, and asks moderators to look again (ADR-0194).</summary>
public sealed class RequestContractorReviewUseCase(IContractorRepository repository, TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(Guid userId, Guid contractorId, CancellationToken cancellationToken = default)
    {
        Contractor? contractor = await repository.FindByIdAsync(contractorId, cancellationToken);
        if (contractor is null || contractor.OwnerUserId != userId)
            return Result.Failure(ContractorErrors.NotFound);

        if (contractor.SuspensionReason is null)
            return Result.Failure(ContractorErrors.NotSuspended);

        if (contractor.ReviewRequestedAt is not null)
            return Result.Success();

        long expectedVersion = contractor.Version;
        contractor.RequestReview(timeProvider.GetUtcNow());
        return await repository.TrySaveAsync(contractor, expectedVersion, cancellationToken)
            ? Result.Success()
            : Result.Failure(ContractorErrors.ConcurrentModification);
    }
}

public sealed class GetMyContractorUseCase(IContractorRepository repository)
{
    public async Task<Result<Contractor>> ExecuteAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var contractor = await repository.FindByOwnerAsync(userId, cancellationToken);
        if (contractor is null)
            return Result.Failure<Contractor>(ContractorErrors.NotFound);

        return Result<Contractor>.Success(contractor);
    }
}

/// <param name="Contractor">The published profile.</param>
/// <param name="Photos">Photos of its work, the cover first (ADR-0215).</param>
public sealed record PublicContractorItem(Contractor Contractor, IReadOnlyList<ListingPhoto> Photos);

/// <summary>Anyone can open a published contractor profile; unpublished ones are not found.</summary>
public sealed class GetPublicContractorUseCase(IContractorRepository repository, IContractorPhotoRepository photos)
{
    public async Task<Result<PublicContractorItem>> ExecuteAsync(
        Guid contractorId,
        CancellationToken cancellationToken = default)
    {
        Contractor? contractor = contractorId == Guid.Empty ? null : await repository.FindByIdAsync(contractorId, cancellationToken);
        return contractor is { IsPublished: true }
            ? Result.Success(new PublicContractorItem(contractor, await photos.ListByListingAsync(contractorId, cancellationToken)))
            : Result.Failure<PublicContractorItem>(ContractorErrors.NotFound);
    }
}

/// <summary>The number of a published contractor, as it was written, on request (ADR-0329).</summary>
public sealed class GetContractorContactUseCase(IContractorRepository repository, NumberRequestCounter requests)
{
    public async Task<Result<string>> ExecuteAsync(Guid contractorId, Guid? visitorUserId = null, CancellationToken cancellationToken = default)
    {
        Contractor? contractor = contractorId == Guid.Empty ? null : await repository.FindByIdAsync(contractorId, cancellationToken);
        if (contractor is not { IsPublished: true })
            return Result.Failure<string>(ContractorErrors.NotFound);

        await requests.CountAsync(contractorId, contractor.OwnerUserId, visitorUserId, cancellationToken);
        return Result.Success(contractor.Phone);
    }
}
