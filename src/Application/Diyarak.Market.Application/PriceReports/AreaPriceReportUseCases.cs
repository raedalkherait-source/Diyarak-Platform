using Diyarak.Market.Property;

namespace Diyarak.Market.Application.PriceReports;

/// <summary>
/// Prices of published listings in one area, offer type, category and currency.
/// <see cref="AveragePricePerSquareMeter"/> and <see cref="MedianPricePerSquareMeter"/> are over
/// price divided by living area, for the <see cref="AreaListingCount"/> listings that state a
/// plausible area; they are null when fewer than the report's minimum do (ADR-0088). The medians
/// are the middle value, or the mean of the two middle values, so one mistyped price cannot move
/// them far (ADR-0095).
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
    int AreaListingCount = 0,
    decimal? MedianPricePerSquareMeter = null);

public interface IAreaPriceReportQuery
{
    public Task<IReadOnlyList<AreaPriceReportEntry>> GetGovernorateReportAsync(
        CancellationToken cancellationToken = default);

    public Task<IReadOnlyList<AreaPriceReportEntry>> GetDistrictReportAsync(
        SyrianGovernorate governorate,
        CancellationToken cancellationToken = default);
}
