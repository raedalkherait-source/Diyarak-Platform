namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketProjectReportRecord
{
    public Guid Id { get; set; }

    public Guid ProjectId { get; set; }

    public int Reason { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
