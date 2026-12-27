namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketOwnerNoticeRecord
{
    public Guid Id { get; set; }

    /// <summary>The listing, agency, package, payment order, project or contractor the notice is about; its kind says which.</summary>
    public Guid SubjectId { get; set; }

    public int Kind { get; set; }

    public DateTimeOffset RecordedAt { get; set; }

    public DateTimeOffset? ProcessedAt { get; set; }

    public int? Outcome { get; set; }
}
