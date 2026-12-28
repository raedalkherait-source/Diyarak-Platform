namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketListingFavoriteRecord
{
    public Guid UserId { get; set; }

    public Guid ListingId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>The price when it was saved (ADR-0226); null when it was on request, or saved before this was kept.</summary>
    public decimal? SavedPriceAmount { get; set; }

    public string? SavedPriceCurrency { get; set; }

    public int? SavedPricePeriod { get; set; }
}
