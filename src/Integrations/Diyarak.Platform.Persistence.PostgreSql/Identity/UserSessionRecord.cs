using Diyarak.Platform.Identity;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class UserSessionRecord
{
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public string CurrentTokenHash { get; set; } = string.Empty;

    public string? PreviousTokenHash { get; set; }

    /// <summary>The latest token given up because its answer seemed lost (ADR-0114).</summary>
    public string? ReplacedTokenHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset LastRotatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }

    public DateTimeOffset? RevokedAt { get; set; }

    /// <summary>Browser family the session was signed in from; null for sessions older than ADR-0098.</summary>
    public SessionBrowser? Browser { get; set; }

    /// <summary>Operating system the session was signed in from; null with <see cref="Browser"/>.</summary>
    public SessionPlatform? Platform { get; set; }
}
