using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Platform.Identity.Application;

public interface IUserSessionRepository
{
    /// <summary>Stages a new session; committed by <see cref="IIdentityUnitOfWork"/>.</summary>
    public Task AddAsync(UserSession session, CancellationToken cancellationToken = default);

    public Task<UserSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Stages changes to a session loaded through <see cref="FindAsync"/>. The commit fails when
    /// another request rotated the same session concurrently.
    /// </summary>
    public Task UpdateAsync(UserSession session, CancellationToken cancellationToken = default);

    /// <summary>Revokes every active session of the user immediately.</summary>
    public Task RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);

    /// <summary>The user's sessions that are neither expired nor signed out, most recently used first.</summary>
    public Task<IReadOnlyList<UserSession>> ListActiveAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default);
}

public sealed record IssuedRefreshToken(string Value, DateTimeOffset ExpiresAt);

public sealed record RefreshedSession(IssuedAccessToken AccessToken, IssuedRefreshToken RefreshToken);

public static class SessionErrors
{
    public static Error Invalid { get; } =
        Error.Validation("identity.session.invalid", "The session has expired or was signed out. Sign in again.");

    public static Error Stale { get; } =
        Error.Conflict("identity.session.stale", "The session was just renewed by another request. Use the latest token.");

    public static Error NotFound { get; } =
        Error.NotFound("identity.session.not_found", "The session does not exist, has ended or belongs to someone else.");
}

internal static class UserSessions
{
    internal static async Task<(IssuedRefreshToken Token, Guid SessionId)> StartAsync(
        IUserSessionRepository sessions,
        Guid userId,
        DateTimeOffset now,
        SessionDevice? device,
        CancellationToken cancellationToken)
    {
        Guid sessionId = Guid.NewGuid();
        (string token, string hash) = RefreshTokens.Create(sessionId);
        var session = UserSession.Start(sessionId, userId, hash, now, device);
        await sessions.AddAsync(session, cancellationToken);
        return (new IssuedRefreshToken(token, session.ExpiresAt), sessionId);
    }
}

/// <summary>Exchanges a valid refresh token for a new access token and a rotated refresh token.</summary>
public sealed class RefreshSessionUseCase(
    IUserSessionRepository sessions,
    IIdentityUnitOfWork unitOfWork,
    IAccessTokenIssuer tokenIssuer,
    TimeProvider timeProvider,
    IEmailTransferRepository? transfers = null)
{
    public async Task<Result<RefreshedSession>> ExecuteAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (!RefreshTokens.TryParse(refreshToken, out Guid sessionId, out string secret))
            return Result.Failure<RefreshedSession>(SessionErrors.Invalid);

        UserSession? session = await sessions.FindAsync(sessionId, cancellationToken);
        if (session is null)
            return Result.Failure<RefreshedSession>(SessionErrors.Invalid);

        string presentedHash = RefreshTokens.Hash(secret);
        (string newToken, string newHash) = RefreshTokens.Create(sessionId);
        DateTimeOffset now = timeProvider.GetUtcNow();

        UserSessionRefreshOutcome outcome = session.Refresh(
            RefreshTokens.HashEquals(session.CurrentTokenHash, presentedHash),
            RefreshTokens.HashEquals(session.PreviousTokenHash, presentedHash),
            RefreshTokens.HashEquals(session.ReplacedTokenHash, presentedHash),
            newHash,
            now);

        switch (outcome)
        {
            case UserSessionRefreshOutcome.Stale:
                return Result.Failure<RefreshedSession>(SessionErrors.Stale);

            case UserSessionRefreshOutcome.ReuseDetected:
                await sessions.UpdateAsync(session, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return Result.Failure<RefreshedSession>(SessionErrors.Invalid);

            case UserSessionRefreshOutcome.Invalid:
                return Result.Failure<RefreshedSession>(SessionErrors.Invalid);
        }

        await sessions.UpdateAsync(session, cancellationToken);

        // A concurrent rotation of the same token won; this request lost the race.
        if (!await unitOfWork.SaveChangesAsync(cancellationToken))
            return Result.Failure<RefreshedSession>(SessionErrors.Stale);

        // Somebody uses the account here, so it does not go to another address (ADR-0270).
        if (transfers is not null)
            await transfers.StopAsync(session.UserId, cancellationToken);

        return Result.Success(
            new RefreshedSession(
                tokenIssuer.Issue(session.UserId, session.Id),
                new IssuedRefreshToken(newToken, session.ExpiresAt)));
    }
}

/// <summary>Signs out one device. Always succeeds so callers learn nothing about the token.</summary>
public sealed class RevokeSessionUseCase(
    IUserSessionRepository sessions,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task ExecuteAsync(string? refreshToken, CancellationToken cancellationToken = default)
    {
        if (!RefreshTokens.TryParse(refreshToken, out Guid sessionId, out string secret))
            return;

        UserSession? session = await sessions.FindAsync(sessionId, cancellationToken);
        if (session is null)
            return;

        string hash = RefreshTokens.Hash(secret);
        if (!RefreshTokens.HashEquals(session.CurrentTokenHash, hash) &&
            !RefreshTokens.HashEquals(session.PreviousTokenHash, hash) &&
            !RefreshTokens.HashEquals(session.ReplacedTokenHash, hash))
        {
            return;
        }

        session.Revoke(timeProvider.GetUtcNow());
        await sessions.UpdateAsync(session, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Signs a user out of every device.</summary>
public sealed class RevokeAllSessionsUseCase(IUserSessionRepository sessions, TimeProvider timeProvider)
{
    public Task ExecuteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User identifier cannot be empty.", nameof(userId));

        return sessions.RevokeAllAsync(userId, timeProvider.GetUtcNow(), cancellationToken);
    }
}

/// <summary>One of the signed-in user's active sessions, as shown on their settings page (ADR-0098).</summary>
public sealed record MySession(
    Guid Id,
    DateTimeOffset SignedInAt,
    DateTimeOffset LastUsedAt,
    DateTimeOffset ExpiresAt,
    SessionDevice? Device,
    bool IsCurrent);

/// <summary>Lists the user's active sessions, marking the one the request came from.</summary>
public sealed class ListMySessionsUseCase(IUserSessionRepository sessions, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<MySession>> ExecuteAsync(Guid userId, Guid? currentSessionId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User identifier cannot be empty.", nameof(userId));

        IReadOnlyList<UserSession> active = await sessions.ListActiveAsync(userId, timeProvider.GetUtcNow(), cancellationToken);

        return [.. active.Select(session => new MySession(
            session.Id,
            session.CreatedAt,
            session.LastRotatedAt,
            session.ExpiresAt,
            session.Device,
            session.Id == currentSessionId))];
    }
}

/// <summary>
/// Signs the user out of one of their devices. Another user's session, or one that already ended,
/// is reported as not found.
/// </summary>
public sealed class RevokeMySessionUseCase(
    IUserSessionRepository sessions,
    IIdentityUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(Guid userId, Guid sessionId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("User identifier cannot be empty.", nameof(userId));

        DateTimeOffset now = timeProvider.GetUtcNow();
        UserSession? session = await sessions.FindAsync(sessionId, cancellationToken);
        if (session is null || session.UserId != userId || !session.IsActive(now))
            return Result.Failure(SessionErrors.NotFound);

        session.Revoke(now);
        await sessions.UpdateAsync(session, cancellationToken);

        // The device renewed its token at the same moment; asking again revokes the renewed session.
        return await unitOfWork.SaveChangesAsync(cancellationToken)
            ? Result.Success()
            : Result.Failure(SessionErrors.Stale);
    }
}
