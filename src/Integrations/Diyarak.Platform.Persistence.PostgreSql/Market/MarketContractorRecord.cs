namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketContractorRecord
{
    public Guid Id { get; set; }

    public Guid OwnerUserId { get; set; }

    public long Version { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string Governorate { get; set; } = string.Empty;

    public string? District { get; set; }

    public int Specialty { get; set; }

    public string Phone { get; set; } = string.Empty;

    public bool IsPublished { get; set; }

    public bool PhoneConfirmedByCode { get; set; }

    public string? SuspensionReason { get; set; }

    public string? RejectionReason { get; set; }

    public bool WasPublished { get; set; }

    public DateTimeOffset? ReviewRequestedAt { get; set; }

    public int? ChangedWhat { get; set; }

    public string? PreviousName { get; set; }

    public DateTimeOffset? ChangedFirstAt { get; set; }

    public DateTimeOffset? ChangedLastAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
