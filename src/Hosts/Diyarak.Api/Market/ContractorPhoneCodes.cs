using Diyarak.Market.Application.Contractors;
using Diyarak.Platform.Identity.Application;

namespace Diyarak.Api.Market;

/// <summary>The codes of sign-in, with their limits (ADR-0123), for the number on a contractor's profile (ADR-0195).</summary>
internal sealed class ContractorPhoneCodes(RequestPhoneVerificationUseCase request, ConfirmPhoneUseCase confirm) : IPhoneCodes
{
    public async Task<Result> SendAsync(string phone, CancellationToken cancellationToken = default)
    {
        Result<DateTimeOffset> sent = await request.ExecuteAsync(phone, cancellationToken);
        return sent.IsSuccess ? Result.Success() : Result.Failure(sent.Error);
    }

    public Task<Result> ConfirmAsync(string phone, string? code, CancellationToken cancellationToken = default) =>
        confirm.ExecuteAsync(phone, code, cancellationToken);
}

/// <summary>Without phone sign-in nothing sends codes.</summary>
internal sealed class NoPhoneCodes : IPhoneCodes
{
    public Task<Result> SendAsync(string phone, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(PhoneAuthenticationErrors.DeliveryFailed));

    public Task<Result> ConfirmAsync(string phone, string? code, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure(PhoneAuthenticationErrors.VerificationFailed));
}
