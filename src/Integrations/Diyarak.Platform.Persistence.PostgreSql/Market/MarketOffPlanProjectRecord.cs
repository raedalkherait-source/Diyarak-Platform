namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketOffPlanProjectRecord
{
    public Guid Id { get; set; }

    public Guid AgencyId { get; set; }

    public long Version { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Governorate { get; set; } = string.Empty;

    public string District { get; set; } = string.Empty;

    public int ConstructionStatus { get; set; }

    public int TotalUnits { get; set; }

    public decimal? MinPriceUsd { get; set; }

    public decimal? MaxPriceUsd { get; set; }

    public DateOnly? ExpectedCompletion { get; set; }

    public bool IsPublished { get; set; }

    public string? SuspensionReason { get; set; }

    public DateTimeOffset? ReviewRequestedAt { get; set; }

    public string? RejectionReason { get; set; }

    public bool WasPublished { get; set; }

    public int? ChangedWhat { get; set; }

    public string? PreviousName { get; set; }

    public DateTimeOffset? ChangedFirstAt { get; set; }

    public DateTimeOffset? ChangedLastAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
