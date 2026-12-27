namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketAgencyReportRecord
{
    public Guid Id { get; set; }

    public Guid AgencyId { get; set; }

    public int Reason { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
