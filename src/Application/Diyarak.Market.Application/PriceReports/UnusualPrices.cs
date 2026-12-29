using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.PriceReports;

/// <summary>
/// A published Listing whose price per square metre is far from the median of comparable ones (ADR-0247). Rents are
/// compared by the month. The place is the district when enough Listings there can be compared, otherwise
/// <see cref="District"/> is null and the whole governorate is meant.
/// </summary>
public sealed record UnusualPrice(
    Guid ListingId,
    string? Headline,
    TransactionIntent TransactionIntent,
    ListingPrice Price,
    DateTimeOffset Since,
    decimal PricePerSquareMeter,
    decimal MedianPricePerSquareMeter,
    int ComparedListings,
    SyrianGovernorate Governorate,
    string? District);

public interface IUnusualPriceQuery
{
    /// <summary>Those published, edited or confirmed since a time, the latest first, without the prices that were accepted.</summary>
    public Task<IReadOnlyList<UnusualPrice>> ListAsync(DateTimeOffset since, int take, CancellationToken cancellationToken = default);
}

/// <summary>
/// The price of a listing that a moderator found right although it is unusual (ADR-0272). Another offer, currency or price per
/// square metre is another price.
/// </summary>
public sealed record AcceptedPrice(TransactionIntent TransactionIntent, Currency Currency, decimal PricePerSquareMeter);

public interface IAcceptedPriceStore
{
    /// <summary>Takes the place of what was accepted before for this listing.</summary>
    /// <returns>Whether the listing exists.</returns>
    public Task<bool> AcceptAsync(Guid listingId, AcceptedPrice price, DateTimeOffset at, CancellationToken cancellationToken = default);
}

/// <summary>A moderator has looked at an unusual price and leaves it, so it is not listed again until it changes (ADR-0272).</summary>
public sealed class AcceptUnusualPriceUseCase(
    IAcceptedPriceStore store,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    /// <param name="listingId">The listing.</param>
    /// <param name="moderatorUserId">Who decides.</param>
    /// <param name="shown">The price that the moderator was shown. If it has changed since, the listing stays on the list.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    public async Task<Result> ExecuteAsync(Guid listingId, Guid moderatorUserId, AcceptedPrice shown, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (listingId == Guid.Empty || moderatorUserId == Guid.Empty || !Enum.IsDefined(shown.TransactionIntent) || shown.PricePerSquareMeter < 0)
            return Result.Failure(ModerationErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                DateTimeOffset now = timeProvider.GetUtcNow();
                if (!await store.AcceptAsync(listingId, shown, now, token))
                    return Result.Failure(ModerationErrors.ListingNotFound);

                await log.AppendAsync(
                    ModerationLogEntries.Create(now, moderatorUserId, ModerationLogAction.UnusualPriceAccepted, ModerationLogSubject.Listing, listingId),
                    token);
                return Result.Success();
            },
            cancellationToken);
    }
}

/// <summary>
/// Prices for moderators to look at (ADR-0247): one far too low is often bait, one far too high mostly a typing mistake.
/// </summary>
public sealed class ListUnusualPricesUseCase(IUnusualPriceQuery query, TimeProvider timeProvider)
{
    /// <summary>From this many times the median on, and down to that part of it. Owners are asked at the same point (ADR-0246).</summary>
    public const decimal FarOff = 4m;

    public const int Maximum = 100;

    /// <summary>A price that nobody looked at leaves the list by itself.</summary>
    public static readonly TimeSpan Period = TimeSpan.FromDays(30);

    public static bool IsFarOff(decimal pricePerSquareMeter, decimal median) =>
        median > 0 && (pricePerSquareMeter >= median * FarOff || pricePerSquareMeter * FarOff <= median);

    public Task<IReadOnlyList<UnusualPrice>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        query.ListAsync(timeProvider.GetUtcNow() - Period, Maximum, cancellationToken);
}
