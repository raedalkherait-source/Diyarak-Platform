namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class EmailAccountRecord
{
    public string Email { get; set; } = string.Empty;

    public Guid UserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
}
