namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketListingDailyStatisticsRecord
{
    /// <summary>The listing, or the project or contractor whose number was asked for (ADR-0330).</summary>
    public Guid ListingId { get; set; }

    public DateOnly Day { get; set; }

    public int Views { get; set; }

    public int ContactReveals { get; set; }
}
