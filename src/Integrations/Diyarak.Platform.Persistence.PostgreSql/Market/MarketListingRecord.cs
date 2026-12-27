namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketListingRecord
{
    public Guid Id { get; set; }

    public Guid PublisherUserId { get; set; }

    /// <summary>Set by the database when the row is added; null for a draft from before ADR-0129.</summary>
    public DateTimeOffset? CreatedAt { get; set; }

    public Guid SubjectId { get; set; }

    public string SubjectType { get; set; } = string.Empty;

    public int Status { get; set; }

    public long Version { get; set; }

    public int? PublishingRole { get; set; }

    public int? TransactionIntent { get; set; }

    public string? Headline { get; set; }

    public string? Description { get; set; }

    /// <summary>The words that the headline and the description are found by (ADR-0219).</summary>
    public string[] TextWords { get; set; } = [];

    public bool? PriceIsOnRequest { get; set; }

    public decimal? PriceAmount { get; set; }

    public string? PriceCurrency { get; set; }

    public DateOnly? AvailableFromDate { get; set; }

    public int? ClosureReason { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public string? ModerationNote { get; set; }

    public DateTimeOffset? ReviewRequestedAt { get; set; }

    public DateTimeOffset? FirstPublishedAt { get; set; }

    public DateTimeOffset? ConfirmedAt { get; set; }

    public DateTimeOffset? ExpiredAt { get; set; }

    public DateTimeOffset? ConfirmationRequestedAt { get; set; }

    public bool? ContactAllowCalls { get; set; }

    public bool? ContactAllowWhatsApp { get; set; }
}
