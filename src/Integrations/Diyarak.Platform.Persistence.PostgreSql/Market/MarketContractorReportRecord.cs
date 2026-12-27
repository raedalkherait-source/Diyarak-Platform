namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketContractorReportRecord
{
    public Guid Id { get; set; }

    public Guid ContractorId { get; set; }

    public int Reason { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
