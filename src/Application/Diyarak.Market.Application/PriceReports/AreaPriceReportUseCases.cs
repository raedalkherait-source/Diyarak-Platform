using Diyarak.Market.Property;

namespace Diyarak.Market.Application.PriceReports;

/// <summary>
/// Prices of published listings in one area, offer type, category and currency.
/// <see cref="AveragePricePerSquareMeter"/> averages price divided by living area over the
/// <see cref="AreaListingCount"/> listings that state a plausible area; it is null when fewer than
/// the report's minimum do (ADR-0088).
/// </summary>
public sealed record AreaPriceReportEntry(
    string Area,
    string TransactionIntent,
    string PropertyCategory,
    int ListingCount,
    decimal MedianPrice,
    decimal AveragePrice,
    decimal MinPrice,
    decimal MaxPrice,
    string Currency,
    decimal? AveragePricePerSquareMeter = null,
    int AreaListingCount = 0);

public interface IAreaPriceReportQuery
{
    public Task<IReadOnlyList<AreaPriceReportEntry>> GetGovernorateReportAsync(
        CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<AreaPriceReportEntry>> GetDistrictReportAsync(
        SyrianGovernorate governorate,
        CancellationToken cancellationToken = default);
}
