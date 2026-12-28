using Diyarak.Market.Listing;
using Diyarak.Market.Property;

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
    /// <summary>Those published, edited or confirmed since a time, the latest first.</summary>
    public Task<IReadOnlyList<UnusualPrice>> ListAsync(DateTimeOffset since, int take, CancellationToken cancellationToken = default);
}

/// <summary>
/// Prices for moderators to look at (ADR-0247): one far too low is often bait, one far too high mostly a typing mistake.
/// </summary>
public sealed class ListUnusualPricesUseCase(IUnusualPriceQuery query, TimeProvider timeProvider)
{
    /// <summary>From this many times the median on, and down to that part of it. Owners are asked at the same point (ADR-0246).</summary>
    public const decimal FarOff = 4m;

    public const int Maximum = 100;

    /// <summary>Nobody marks a price as looked at, so it leaves the list by itself.</summary>
    public static readonly TimeSpan Period = TimeSpan.FromDays(30);

    public static bool IsFarOff(decimal pricePerSquareMeter, decimal median) =>
        median > 0 && (pricePerSquareMeter >= median * FarOff || pricePerSquareMeter * FarOff <= median);

    public Task<IReadOnlyList<UnusualPrice>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        query.ListAsync(timeProvider.GetUtcNow() - Period, Maximum, cancellationToken);
}
