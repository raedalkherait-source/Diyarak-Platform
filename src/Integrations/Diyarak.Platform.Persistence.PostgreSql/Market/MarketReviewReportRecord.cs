namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketReviewReportRecord
{
    public Guid Id { get; set; }

    public Guid ReviewId { get; set; }

    public int Reason { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
