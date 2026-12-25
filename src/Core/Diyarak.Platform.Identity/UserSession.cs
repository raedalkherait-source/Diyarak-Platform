using Diyarak.Platform.SharedKernel;

namespace Diyarak.Platform.Identity;

public enum UserSessionRefreshOutcome
{
    Refreshed = 1,

    /// <summary>The token is unknown, expired, or the session was revoked.</summary>
    Invalid = 2,

    /// <summary>The previous token was presented shortly after rotation, typically by a parallel request.</summary>
    Stale = 3,

    /// <summary>
    /// A token was replayed that its holder should have replaced long ago, or that the session has
    /// given up; the session has been revoked.
    /// </summary>
    ReuseDetected = 4,
}

/// <summary>
/// A long-lived sign-in on one device. Only hashes of refresh tokens are stored. Each refresh
/// rotates the token. When its answer never reached the device, the device comes back with the
/// previous token and gets another one (ADR-0114). Two holders of one session show themselves by
/// replaying a token given up that way, or an old one after a day; either revokes the session,
/// which limits the damage of a stolen refresh token.
/// </summary>
public sealed class UserSession : AggregateRoot<Guid>
{
    public static readonly TimeSpan IdleLifetime = TimeSpan.FromDays(30);

    public static readonly TimeSpan AbsoluteLifetime = TimeSpan.FromDays(90);

    public static readonly TimeSpan RotationGracePeriod = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long after a rotation the previous token still gets a new one, because the answer may
    /// have been lost on its way to the device (ADR-0114).
    /// </summary>
    public static readonly TimeSpan LostAnswerPeriod = TimeSpan.FromDays(1);

    private UserSession(
        Guid id,
        Guid userId,
        string currentTokenHash,
        string? previousTokenHash,
        string? replacedTokenHash,
        DateTimeOffset createdAt,
        DateTimeOffset lastRotatedAt,
        DateTimeOffset expiresAt,
        DateTimeOffset? revokedAt,
        SessionDevice? device)
        : base(id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Session identifier cannot be empty.", nameof(id));

        if (userId == Guid.Empty)
            throw new ArgumentException("User identifier cannot be empty.", nameof(userId));

        ArgumentException.ThrowIfNullOrWhiteSpace(currentTokenHash);

        UserId = userId;
        CurrentTokenHash = currentTokenHash;
        PreviousTokenHash = previousTokenHash;
        ReplacedTokenHash = replacedTokenHash;
        CreatedAt = createdAt;
        LastRotatedAt = lastRotatedAt;
        ExpiresAt = expiresAt;
        RevokedAt = revokedAt;
        Device = device;
    }

    public Guid UserId { get; }

    public string CurrentTokenHash { get; private set; }

    public string? PreviousTokenHash { get; private set; }

    /// <summary>The latest token given up because its answer seemed lost. Nobody should present it.</summary>
    public string? ReplacedTokenHash { get; private set; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset LastRotatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>The browser and system the session was signed in from; unknown for older sessions.</summary>
    public SessionDevice? Device { get; }

    public static UserSession Start(Guid id, Guid userId, string tokenHash, DateTimeOffset now, SessionDevice? device = null) =>
        new(id, userId, tokenHash, null, null, now, now, now + IdleLifetime, null, device);

    public static UserSession Restore(
        Guid id,
        Guid userId,
        string currentTokenHash,
        string? previousTokenHash,
        string? replacedTokenHash,
        DateTimeOffset createdAt,
        DateTimeOffset lastRotatedAt,
        DateTimeOffset expiresAt,
        DateTimeOffset? revokedAt,
        SessionDevice? device = null) =>
        new(id, userId, currentTokenHash, previousTokenHash, replacedTokenHash, createdAt, lastRotatedAt, expiresAt, revokedAt, device);

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    /// <summary>
    /// Rotates the session when the presented token matches the current token, or the previous one
    /// whose replacement seems lost. The caller compares token hashes in constant time and passes the
    /// results in <paramref name="matchesCurrent"/>, <paramref name="matchesPrevious"/> and
    /// <paramref name="matchesReplaced"/>.
    /// </summary>
    public UserSessionRefreshOutcome Refresh(
        bool matchesCurrent,
        bool matchesPrevious,
        bool matchesReplaced,
        string newTokenHash,
        DateTimeOffset now)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newTokenHash);

        if (!IsActive(now))
            return UserSessionRefreshOutcome.Invalid;

        if (matchesCurrent)
        {
            PreviousTokenHash = CurrentTokenHash;
            Rotate(newTokenHash, now);
            return UserSessionRefreshOutcome.Refreshed;
        }

        if (!matchesPrevious && !matchesReplaced)
            return UserSessionRefreshOutcome.Invalid;

        TimeSpan sinceRotation = now - LastRotatedAt;
        if (sinceRotation <= RotationGracePeriod)
            return UserSessionRefreshOutcome.Stale;

        if (matchesPrevious && sinceRotation <= LostAnswerPeriod)
        {
            // The previous token stays the previous one: this answer can be lost as well.
            ReplacedTokenHash = CurrentTokenHash;
            Rotate(newTokenHash, now);
            return UserSessionRefreshOutcome.Refreshed;
        }

        Revoke(now);
        return UserSessionRefreshOutcome.ReuseDetected;
    }

    private void Rotate(string newTokenHash, DateTimeOffset now)
    {
        CurrentTokenHash = newTokenHash;
        LastRotatedAt = now;

        DateTimeOffset idleExpiry = now + IdleLifetime;
        DateTimeOffset absoluteExpiry = CreatedAt + AbsoluteLifetime;
        ExpiresAt = idleExpiry < absoluteExpiry ? idleExpiry : absoluteExpiry;
    }

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}
