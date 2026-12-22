using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlAreaPriceReportQuery(PlatformDbContext context)
    : IAreaPriceReportQuery
{
    /// <summary>Groups, and prices per square metre, need this many listings to be reported.</summary>
    internal const int MinimumListings = 3;

    /// <summary>
    /// Smaller living areas are almost always typing mistakes, and dividing by them would swamp the
    /// average price per square metre (ADR-0088).
    /// </summary>
    internal const decimal MinimumSquareMeters = 10m;

    private static readonly int[] ReportableCategories =
    [
        (int)PropertyCategory.Apartment,
        (int)PropertyCategory.House,
        (int)PropertyCategory.Plot,
        (int)PropertyCategory.CommercialProperty,
    ];

    public async Task<IReadOnlyList<AreaPriceReportEntry>> GetGovernorateReportAsync(
        CancellationToken cancellationToken = default)
    {
        List<PriceGroup<int?>> groups = await GovernorateGroups().ToListAsync(cancellationToken);
        return groups
            .Select(g => ToEntry(((SyrianGovernorate)g.Area!.Value).ToString(), g))
            .ToArray();
    }

    public async Task<IReadOnlyList<AreaPriceReportEntry>> GetDistrictReportAsync(
        SyrianGovernorate governorate,
        CancellationToken cancellationToken = default)
    {
        List<PriceGroup<string?>> groups = await DistrictGroups(governorate).ToListAsync(cancellationToken);
        return groups.Select(g => ToEntry(g.Area!, g)).ToArray();
    }

    internal IQueryable<PriceGroup<int?>> GovernorateGroups() =>
        BaseQuery()
            .Where(pair => pair.Property.Governorate.HasValue)
            .GroupBy(pair => new
            {
                Area = pair.Property.Governorate,
                pair.Listing.TransactionIntent,
                pair.Property.Category,
                pair.Listing.PriceCurrency,
            })
            .Where(g => g.Count() >= MinimumListings)
            .Select(g => new PriceGroup<int?>
            {
                Area = g.Key.Area,
                TransactionIntent = g.Key.TransactionIntent,
                Category = g.Key.Category,
                Currency = g.Key.PriceCurrency,
                Count = g.Count(),
                Average = g.Average(x => x.Listing.PriceAmount!.Value),
                Minimum = g.Min(x => x.Listing.PriceAmount!.Value),
                Maximum = g.Max(x => x.Listing.PriceAmount!.Value),
                AreaCount = g.Count(x => x.SquareMeters != null),
                PerSquareMeter = g
                    .Where(x => x.SquareMeters != null)
                    .Average(x => (decimal?)(x.Listing.PriceAmount!.Value / x.SquareMeters!.Value)),
            })
            .OrderBy(x => x.Area)
            .ThenBy(x => x.TransactionIntent)
            .ThenBy(x => x.Category);

    internal IQueryable<PriceGroup<string?>> DistrictGroups(SyrianGovernorate governorate)
    {
        int governorateValue = (int)governorate;

        return BaseQuery()
            .Where(pair =>
                pair.Property.Governorate == governorateValue &&
                pair.Property.District != null)
            .GroupBy(pair => new
            {
                Area = pair.Property.District,
                pair.Listing.TransactionIntent,
                pair.Property.Category,
                pair.Listing.PriceCurrency,
            })
            .Where(g => g.Count() >= MinimumListings)
            .Select(g => new PriceGroup<string?>
            {
                Area = g.Key.Area,
                TransactionIntent = g.Key.TransactionIntent,
                Category = g.Key.Category,
                Currency = g.Key.PriceCurrency,
                Count = g.Count(),
                Average = g.Average(x => x.Listing.PriceAmount!.Value),
                Minimum = g.Min(x => x.Listing.PriceAmount!.Value),
                Maximum = g.Max(x => x.Listing.PriceAmount!.Value),
                AreaCount = g.Count(x => x.SquareMeters != null),
                PerSquareMeter = g
                    .Where(x => x.SquareMeters != null)
                    .Average(x => (decimal?)(x.Listing.PriceAmount!.Value / x.SquareMeters!.Value)),
            })
            .OrderBy(x => x.Area)
            .ThenBy(x => x.TransactionIntent)
            .ThenBy(x => x.Category);
    }

    private static AreaPriceReportEntry ToEntry<TArea>(string area, PriceGroup<TArea> group) =>
        new(
            area,
            ((TransactionIntent)group.TransactionIntent!.Value).ToString(),
            ((PropertyCategory)group.Category).ToString(),
            group.Count,
            group.Average,
            group.Average,
            group.Minimum,
            group.Maximum,
            group.Currency!,
            group.AreaCount >= MinimumListings && group.PerSquareMeter.HasValue
                ? Math.Round(group.PerSquareMeter.Value, 2, MidpointRounding.AwayFromZero)
                : null,
            group.AreaCount);

    private IQueryable<ListingWithProperty> BaseQuery()
    {
        return context.MarketListings
            .AsNoTracking()
            .Where(l =>
                l.Status == (int)ListingStatus.Published &&
                l.SubjectType == MarketListingSubjectTypes.Property &&
                l.PriceIsOnRequest == false &&
                l.PriceAmount.HasValue &&
                l.PriceCurrency != null &&
                l.TransactionIntent.HasValue)
            .Join(
                context.MarketProperties.AsNoTracking()
                    .Where(p => ReportableCategories.Contains(p.Category)),
                l => l.SubjectId,
                p => p.Id,
                (l, p) => new
                {
                    Listing = l,
                    Property = p,
                    // Living area in square metres, converted as the search filter does.
                    SquareMeters = !p.LivingAreaValue.HasValue || !p.LivingAreaUnit.HasValue
                        ? null
                        : p.LivingAreaUnit.Value == (int)AreaUnit.SquareMeter
                            ? p.LivingAreaValue
                            : p.LivingAreaUnit.Value == (int)AreaUnit.SquareFoot
                                ? p.LivingAreaValue * 0.09290304m
                                : p.LivingAreaUnit.Value == (int)AreaUnit.Hectare
                                    ? p.LivingAreaValue * 10_000m
                                    : p.LivingAreaUnit.Value == (int)AreaUnit.Dunum
                                        ? p.LivingAreaValue * 1_000m
                                        : (decimal?)null,
                })
            .Select(pair => new ListingWithProperty
            {
                Listing = pair.Listing,
                Property = pair.Property,
                SquareMeters = pair.SquareMeters >= MinimumSquareMeters ? pair.SquareMeters : null,
            });
    }

    internal sealed class PriceGroup<TArea>
    {
        public TArea Area { get; init; } = default!;
        public int? TransactionIntent { get; init; }
        public int Category { get; init; }
        public string? Currency { get; init; }
        public int Count { get; init; }
        public decimal Average { get; init; }
        public decimal Minimum { get; init; }
        public decimal Maximum { get; init; }
        public int AreaCount { get; init; }
        public decimal? PerSquareMeter { get; init; }
    }

    private sealed class ListingWithProperty
    {
        public MarketListingRecord Listing { get; init; } = null!;
        public MarketPropertyRecord Property { get; init; } = null!;
        public decimal? SquareMeters { get; init; }
    }
}
