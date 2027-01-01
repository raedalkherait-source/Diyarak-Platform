namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class EmailVerificationChallengeRecord
{
    public Guid Id { get; set; }

    public string Email { get; set; } = string.Empty;

    public string CodeHash { get; set; } = string.Empty;

    public DateTimeOffset IssuedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public int FailedAttempts { get; set; }

    public DateTimeOffset? ConsumedAt { get; set; }

    public bool DeliveryFailed { get; set; }

    public bool AddressRefused { get; set; }
}
