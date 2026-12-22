namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketModerationLogRecord
{
    public Guid Id { get; set; }

    public DateTimeOffset OccurredAt { get; set; }

    public Guid ModeratorUserId { get; set; }

    public int Action { get; set; }

    public int SubjectType { get; set; }

    public Guid SubjectId { get; set; }

    public string? Note { get; set; }

    public string? Details { get; set; }
}
