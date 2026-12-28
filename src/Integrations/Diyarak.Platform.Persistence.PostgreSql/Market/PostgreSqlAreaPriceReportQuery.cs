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
    /// price per square metre (ADR-0088).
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
        List<PriceRow<int>> rows = await GovernorateRows().ToListAsync(cancellationToken);
        return Summarize(rows, Comparer<int>.Default, area => ((SyrianGovernorate)area).ToString());
    }

    public async Task<IReadOnlyList<AreaPriceReportEntry>> GetDistrictReportAsync(
        SyrianGovernorate governorate,
        CancellationToken cancellationToken = default)
    {
        List<PriceRow<string>> rows = await DistrictRows(governorate).ToListAsync(cancellationToken);
        return Summarize(WithOneSpelling(rows), StringComparer.Ordinal, area => area);
    }

    /// <summary>
    /// Gives all spellings of a district the most common one, so that its listings are counted
    /// together (ADR-0126).
    /// </summary>
    internal static IEnumerable<PriceRow<string>> WithOneSpelling(IReadOnlyCollection<PriceRow<string>> rows)
    {
        Dictionary<string, string> names = rows
            .GroupBy(row => PlaceName.Key(row.Area), StringComparer.Ordinal)
            .ToDictionary(
                place => place.Key,
                place => place
                    .GroupBy(row => row.Area, StringComparer.Ordinal)
                    .OrderByDescending(spelling => spelling.Count())
                    .ThenBy(spelling => spelling.Key, StringComparer.Ordinal)
                    .First().Key,
                StringComparer.Ordinal);

        return rows.Select(row => row with { Area = names[PlaceName.Key(row.Area)] });
    }

    internal IQueryable<PriceRow<int>> GovernorateRows() =>
        BaseQuery()
            .Where(pair => pair.Property.Governorate.HasValue)
            .Select(pair => new PriceRow<int>
            {
                Area = pair.Property.Governorate!.Value,
                TransactionIntent = pair.Listing.TransactionIntent!.Value,
                Category = pair.Property.Category,
                Currency = pair.Listing.PriceCurrency!,
                Price = pair.Listing.PriceCompared!.Value,
                SquareMeters = pair.SquareMeters,
            });

    internal IQueryable<PriceRow<string>> DistrictRows(SyrianGovernorate governorate)
    {
        int governorateValue = (int)governorate;

        return BaseQuery()
            .Where(pair =>
                pair.Property.Governorate == governorateValue &&
                pair.Property.District != null)
            .Select(pair => new PriceRow<string>
            {
                Area = pair.Property.District!,
                TransactionIntent = pair.Listing.TransactionIntent!.Value,
                Category = pair.Property.Category,
                Currency = pair.Listing.PriceCurrency!,
                Price = pair.Listing.PriceCompared!.Value,
                SquareMeters = pair.SquareMeters,
            });
    }

    /// <summary>
    /// Groups the listings by area, offer type, category and currency, keeps groups of at least
    /// <see cref="MinimumListings"/>, and computes their figures. EF Core cannot translate a median,
    /// so every figure is computed here from one row per listing (ADR-0095).
    /// </summary>
    internal static IReadOnlyList<AreaPriceReportEntry> Summarize<TArea>(
        IEnumerable<PriceRow<TArea>> rows,
        IComparer<TArea> areaOrder,
        Func<TArea, string> areaName)
        where TArea : notnull =>
        [.. rows
            .GroupBy(row => (row.Area, row.TransactionIntent, row.Category, row.Currency))
            .Where(group => group.Count() >= MinimumListings)
            .OrderBy(group => group.Key.Area, areaOrder)
            .ThenBy(group => group.Key.TransactionIntent)
            .ThenBy(group => group.Key.Category)
            .ThenBy(group => group.Key.Currency, StringComparer.Ordinal)
            .Select(group => ToEntry(areaName(group.Key.Area), group.Key.TransactionIntent, group.Key.Category, group.Key.Currency, [.. group]))];

    /// <summary>The middle value of sorted values, or the mean of the two middle values.</summary>
    internal static decimal Median(IReadOnlyList<decimal> sorted)
    {
        ArgumentOutOfRangeException.ThrowIfZero(sorted.Count);
        int middle = sorted.Count / 2;
        return sorted.Count % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2m;
    }

    private static AreaPriceReportEntry ToEntry<TArea>(
        string area,
        int transactionIntent,
        int category,
        string currency,
        IReadOnlyList<PriceRow<TArea>> group)
    {
        decimal[] prices = [.. group.Select(row => row.Price).Order()];
        decimal[] perSquareMeter = [.. group
            .Where(row => row.SquareMeters.HasValue)
            .Select(row => row.Price / row.SquareMeters!.Value)
            .Order()];
        bool perSquareMeterKnown = perSquareMeter.Length >= MinimumListings;

        return new AreaPriceReportEntry(
            area,
            ((TransactionIntent)transactionIntent).ToString(),
            ((PropertyCategory)category).ToString(),
            prices.Length,
            Round(Median(prices)),
            prices.Average(),
            prices[0],
            prices[^1],
            currency,
            perSquareMeterKnown ? Round(perSquareMeter.Average()) : null,
            perSquareMeter.Length,
            perSquareMeterKnown ? Round(Median(perSquareMeter)) : null);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    internal IQueryable<ListingWithProperty> BaseQuery()
    {
        return context.MarketListings
            .AsNoTracking()
            .Where(l =>
                l.Status == (int)ListingStatus.Published &&
                l.SubjectType == MarketListingSubjectTypes.Property &&
                l.PriceIsOnRequest == false &&
                l.PriceCompared.HasValue &&
                l.PriceCurrency != null &&
                l.TransactionIntent.HasValue &&
                // A rent that does not say what it is paid for cannot be compared (ADR-0224).
                (l.TransactionIntent == (int)TransactionIntent.Sell || l.PricePeriod.HasValue))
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

    /// <summary>One published listing with a price, as the report groups it.</summary>
    internal sealed record PriceRow<TArea>
    {
        public TArea Area { get; init; } = default!;
        public int TransactionIntent { get; init; }
        public int Category { get; init; }
        public string Currency { get; init; } = "";
        public decimal Price { get; init; }

        /// <summary>Living area in square metres; null when unknown or under <see cref="MinimumSquareMeters"/>.</summary>
        public decimal? SquareMeters { get; init; }
    }

    internal sealed class ListingWithProperty
    {
        public MarketListingRecord Listing { get; init; } = null!;
        public MarketPropertyRecord Property { get; init; } = null!;
        public decimal? SquareMeters { get; init; }
    }
}
