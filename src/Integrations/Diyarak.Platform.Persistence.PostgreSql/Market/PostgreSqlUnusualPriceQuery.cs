using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>Compares each published Listing with the medians that the price report shows (ADR-0247).</summary>
internal sealed class PostgreSqlUnusualPriceQuery(PlatformDbContext context) : IUnusualPriceQuery
{
    public async Task<IReadOnlyList<UnusualPrice>> ListAsync(DateTimeOffset since, int take, CancellationToken cancellationToken = default)
    {
        // All of them, as in the report: EF Core cannot translate a median, and the old ones belong to it.
        List<Row> rows = await Rows().ToListAsync(cancellationToken);

        Dictionary<Guid, MarketAcceptedPriceRecord> accepted = await context.MarketAcceptedPrices.AsNoTracking().ToDictionaryAsync(price => price.ListingId, cancellationToken);

        var governorates = Medians(rows, row => row.Governorate);
        var districts = Medians(rows.Where(row => row.DistrictKey.Length > 0), row => (row.Governorate, row.DistrictKey));

        Found[] found =
        [
            .. rows
                // A night costs more than the thirtieth part of a month: that says nothing about the price.
                .Where(row => row.Since >= since && row.Period != (int)RentPeriod.Day)
                .Select(row =>
                    districts.TryGetValue(((row.Governorate, row.DistrictKey), row.Kind), out Compared? district) ? new Found(row, district, true)
                    : governorates.TryGetValue((row.Governorate, row.Kind), out Compared? governorate) ? new Found(row, governorate, false)
                    : null)
                .OfType<Found>()
                .Where(item => ListUnusualPricesUseCase.IsFarOff(item.Row.PerSquareMeter, item.Compared.Median))
                // An accepted price still belongs to the medians.
                .Where(item => !(accepted.TryGetValue(item.Row.ListingId, out MarketAcceptedPriceRecord? price) && IsStill(price, item.Row)))
                .OrderByDescending(item => item.Row.Since)
                .ThenBy(item => item.Row.ListingId)
                .Take(take),
        ];

        Guid[] ids = [.. found.Select(item => item.Row.ListingId)];
        Dictionary<Guid, MarketListingRecord> listings = await context.MarketListings
            .AsNoTracking()
            .Where(listing => ids.Contains(listing.Id))
            .ToDictionaryAsync(listing => listing.Id, cancellationToken);

        return
        [
            .. found
                // Deleted between the two queries.
                .Where(item => listings.ContainsKey(item.Row.ListingId))
                .Select(item =>
                {
                    MarketListingRecord listing = listings[item.Row.ListingId];
                    return new UnusualPrice(
                        listing.Id,
                        listing.Headline,
                        (TransactionIntent)item.Row.Kind.TransactionIntent,
                        ListingPrice.Known(
                            new Money(listing.PriceAmount!.Value, Currency.Create(listing.PriceCurrency!)),
                            (RentPeriod?)listing.PricePeriod,
                            listing.PriceIsNegotiable),
                        item.Row.Since,
                        Rounded(item.Row.PerSquareMeter),
                        decimal.Round(item.Compared.Median, 2),
                        item.Compared.Count,
                        (SyrianGovernorate)item.Row.Governorate,
                        item.InDistrict ? item.Row.District : null);
                }),
        ];
    }

    private static decimal Rounded(decimal perSquareMeter) => decimal.Round(perSquareMeter, 2);

    private static bool IsStill(MarketAcceptedPriceRecord accepted, Row row) =>
        accepted.TransactionIntent == row.TransactionIntent &&
        string.Equals(accepted.Currency, row.Currency, StringComparison.Ordinal) &&
        accepted.PricePerSquareMeter == Rounded(row.PerSquareMeter);

    internal IQueryable<Row> Rows() =>
        new PostgreSqlAreaPriceReportQuery(context).BaseQuery()
            .Where(pair => pair.Property.Governorate.HasValue && pair.SquareMeters.HasValue)
            .Select(pair => new Row
            {
                ListingId = pair.Listing.Id,
                Since = pair.Listing.ConfirmedAt ?? pair.Listing.FirstPublishedAt ?? DateTimeOffset.MinValue,
                Governorate = pair.Property.Governorate!.Value,
                District = pair.Property.District,
                TransactionIntent = pair.Listing.TransactionIntent!.Value,
                Category = pair.Property.Category,
                Currency = pair.Listing.PriceCurrency!,
                Period = pair.Listing.PricePeriod,
                Price = pair.Listing.PriceCompared!.Value,
                SquareMeters = pair.SquareMeters!.Value,
            });

    private static Dictionary<(TPlace Place, Kind Kind), Compared> Medians<TPlace>(IEnumerable<Row> rows, Func<Row, TPlace> place) =>
        rows
            .GroupBy(row => (Place: place(row), row.Kind), row => row.PerSquareMeter)
            .Select(group => (group.Key, Prices: group.Order().ToArray()))
            .Where(group => group.Prices.Length >= PostgreSqlAreaPriceReportQuery.MinimumListings)
            .ToDictionary(group => group.Key, group => new Compared(PostgreSqlAreaPriceReportQuery.Median(group.Prices), group.Prices.Length));

    internal readonly record struct Kind(int TransactionIntent, int Category, string Currency);

    private sealed record Compared(decimal Median, int Count);

    private sealed record Found(Row Row, Compared Compared, bool InDistrict);

    internal sealed class Row
    {
        private string? _districtKey;

        public Guid ListingId { get; init; }
        public DateTimeOffset Since { get; init; }
        public int Governorate { get; init; }
        public string? District { get; init; }
        public int TransactionIntent { get; init; }
        public int Category { get; init; }
        public string Currency { get; init; } = "";
        public int? Period { get; init; }
        public decimal Price { get; init; }
        public decimal SquareMeters { get; init; }

        public Kind Kind => new(TransactionIntent, Category, Currency);
        public decimal PerSquareMeter => Price / SquareMeters;

        /// <summary>The same for all spellings of a district (ADR-0126); empty without one.</summary>
        public string DistrictKey => _districtKey ??= District is null ? "" : PlaceName.Key(District);
    }
}
