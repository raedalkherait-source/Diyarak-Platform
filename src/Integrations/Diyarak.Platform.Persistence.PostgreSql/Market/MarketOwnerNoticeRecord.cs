namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketOwnerNoticeRecord
{
    public Guid Id { get; set; }

    public Guid ListingId { get; set; }

    public int Kind { get; set; }

    public DateTimeOffset RecordedAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public int? Outcome { get; set; }
}
