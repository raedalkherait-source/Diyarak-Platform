namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketModeratorRecord
{
    public Guid UserId { get; set; }

    public DateTimeOffset AddedAt { get; set; }

    public Guid AddedByUserId { get; set; }
}
