using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Reviews;

/// <summary>Who does not want to hear of new reviews by email (ADR-0326). Everybody else does.</summary>
public interface IReviewEmailStore
{
    public Task<bool> AreStoppedAsync(Guid userId, CancellationToken cancellationToken = default);

    public Task SetStoppedAsync(Guid userId, bool stopped, CancellationToken cancellationToken = default);
}

/// <param name="Enabled">Whether the owner hears of new reviews by email.</param>
/// <param name="HasPage">Whether the user has an agency or a contractor profile that can be reviewed.</param>
public sealed record ReviewEmailSetting(bool Enabled, bool HasPage);

public sealed class GetReviewEmailsUseCase(IReviewEmailStore store, IAgencyRepository agencies, IContractorRepository contractors)
{
    public async Task<ReviewEmailSetting> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default) =>
        new(!await store.AreStoppedAsync(userId, cancellationToken),
            await agencies.FindByOwnerAsync(userId, cancellationToken) is not null ||
            await contractors.FindByOwnerAsync(userId, cancellationToken) is not null);
}

/// <summary>Turns the emails on or off: for who is signed in, or off for whoever has a link from one of them.</summary>
public sealed class SetReviewEmailsUseCase(IReviewEmailStore store)
{
    public static Error InvalidStopLink { get; } =
        Error.Validation("market.review_emails.invalid_stop_link", "The link to stop emails about reviews is incomplete or no longer valid.");

    public async Task<Result> ExecuteAsync(Guid userId, bool enabled, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Result.Failure(InvalidStopLink);

        await store.SetStoppedAsync(userId, !enabled, cancellationToken);
        return Result.Success();
    }
}
