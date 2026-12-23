namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketSavedSearchRecord
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Query { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastSeenAt { get; set; }

    public bool AlertsEnabled { get; set; }

    public DateTimeOffset? LastAlertedAt { get; set; }

    /// <summary>When an alert run last checked this user, whether or not it sent anything.</summary>
    public DateTimeOffset? LastAlertCheckedAt { get; set; }
}
