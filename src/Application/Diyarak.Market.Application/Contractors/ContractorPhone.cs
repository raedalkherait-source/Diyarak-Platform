using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Contractors;

/// <summary>Sends and checks one-time codes without Market depending on Identity.</summary>
public interface IPhoneCodes
{
    public Task<Result> SendAsync(string phone, CancellationToken cancellationToken = default);

    public Task<Result> ConfirmAsync(string phone, string? code, CancellationToken cancellationToken = default);
}

/// <summary>Only a number that belongs to the owner of a profile is shown to visitors (ADR-0195).</summary>
public static class ContractorPhone
{
    /// <summary>The number is confirmed by a code, or the owner signs in with it.</summary>
    public static async Task<bool> IsConfirmedAsync(
        Contractor contractor,
        IPublisherPhoneLookup phones,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contractor);
        ArgumentNullException.ThrowIfNull(phones);
        return contractor.PhoneConfirmedByCode ||
            (await phones.FindVerifiedPhoneAsync(contractor.OwnerUserId, cancellationToken))?.Value == contractor.Phone;
    }
}

/// <summary>Sends a code to the number on the caller's profile.</summary>
public sealed class SendContractorPhoneCodeUseCase(IContractorRepository repository, IPublisherPhoneLookup phones, IPhoneCodes codes)
{
    public async Task<Result> ExecuteAsync(Guid userId, Guid contractorId, CancellationToken cancellationToken = default)
    {
        Contractor? contractor = await repository.FindByIdAsync(contractorId, cancellationToken);
        if (contractor is null || contractor.OwnerUserId != userId)
            return Result.Failure(ContractorErrors.NotFound);

        // Each message costs money.
        if (await ContractorPhone.IsConfirmedAsync(contractor, phones, cancellationToken))
            return Result.Failure(ContractorErrors.PhoneAlreadyConfirmed);

        return await codes.SendAsync(contractor.Phone, cancellationToken);
    }
}

/// <summary>Confirms the number on the caller's profile with the code that was sent to it.</summary>
public sealed class ConfirmContractorPhoneUseCase(IContractorRepository repository, IPublisherPhoneLookup phones, IPhoneCodes codes)
{
    public async Task<Result> ExecuteAsync(Guid userId, Guid contractorId, string? code, CancellationToken cancellationToken = default)
    {
        Contractor? contractor = await repository.FindByIdAsync(contractorId, cancellationToken);
        if (contractor is null || contractor.OwnerUserId != userId)
            return Result.Failure(ContractorErrors.NotFound);

        if (await ContractorPhone.IsConfirmedAsync(contractor, phones, cancellationToken))
            return Result.Failure(ContractorErrors.PhoneAlreadyConfirmed);

        Result confirmed = await codes.ConfirmAsync(contractor.Phone, code, cancellationToken);
        if (!confirmed.IsSuccess)
            return confirmed;

        // The version guards the number: one that was changed in the meantime is not confirmed.
        long expectedVersion = contractor.Version;
        contractor.ConfirmPhone();
        return await repository.TrySaveAsync(contractor, expectedVersion, cancellationToken)
            ? Result.Success()
            : Result.Failure(ContractorErrors.ConcurrentModification);
    }
}
