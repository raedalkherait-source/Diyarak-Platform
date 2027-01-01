using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application.Tests;

internal sealed class CapturingOtpSender : IOtpSender
{
    public List<(EmailAddress Email, string Code)> Sent { get; } = [];

    public bool Fail { get; set; }

    public bool RefuseRecipient { get; set; }

    /// <summary>Whether the last message could be cancelled with its request.</summary>
    public bool Cancellable { get; private set; }

    public Task SendAsync(EmailAddress email, string code, CancellationToken cancellationToken = default)
    {
        Cancellable = cancellationToken.CanBeCanceled;
        if (Fail)
            throw new OtpDeliveryException("server down") { RecipientRefused = RefuseRecipient };

        lock (Sent)
            Sent.Add((email, code));
        return Task.CompletedTask;
    }
}

internal sealed class FakeTokenIssuer : IAccessTokenIssuer
{
    public string Issuer => "https://auth.diyarak.test";

    /// <summary>The session of each issued token, in order.</summary>
    public List<Guid?> SessionIds { get; } = [];

    public IssuedAccessToken Issue(Guid userId, Guid? sessionId = null)
    {
        SessionIds.Add(sessionId);
        return new($"token-for-{userId:N}", new DateTimeOffset(2026, 11, 20, 11, 0, 0, TimeSpan.Zero));
    }
}

/// <summary>
/// Stages changes like the PostgreSQL adapter and only makes them visible after SaveChangesAsync.
/// </summary>
internal sealed class InMemoryIdentityStore
    : IEmailVerificationChallengeRepository,
      IEmailAccountRepository,
      IIdentityUnitOfWork,
      IUserSessionRepository,
      IEmailTransferRepository,
      ISignInDataRetentionStore
{
    public Dictionary<Guid, EmailTransfer> Transfers { get; } = [];

    private readonly List<EmailTransfer> _completed = [];

    public Task<EmailTransfer?> FindForEmailAsync(EmailAddress newEmail, CancellationToken cancellationToken = default) =>
        Task.FromResult(Transfers.Values.SingleOrDefault(transfer => transfer.NewEmail == newEmail));

    public Task CompleteAsync(EmailTransfer transfer, CancellationToken cancellationToken = default)
    {
        _completed.Add(transfer);
        return Task.CompletedTask;
    }

    public Task StopAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        Transfers.Remove(userId);
        return Task.CompletedTask;
    }

    public Task<int> DeleteTransfersRequestedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default) =>
        Task.FromResult(Transfers.Where(entry => entry.Value.RequestedAt < cutoff).Select(entry => entry.Key).ToArray().Count(Transfers.Remove));

    private readonly List<UserSession> _stagedSessions = [];

    public Dictionary<Guid, UserSession> Sessions { get; } = [];

    public Task AddAsync(UserSession session, CancellationToken cancellationToken = default)
    {
        _stagedSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<UserSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Sessions.TryGetValue(sessionId, out UserSession? session)
                ? UserSession.Restore(session.Id, session.UserId, session.CurrentTokenHash, session.PreviousTokenHash, session.ReplacedTokenHash, session.CreatedAt, session.LastRotatedAt, session.ExpiresAt, session.RevokedAt, session.Device)
                : null);

    public Task UpdateAsync(UserSession session, CancellationToken cancellationToken = default)
    {
        _stagedSessions.Add(session);
        return Task.CompletedTask;
    }

    public Task RevokeAllAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        foreach (UserSession session in Sessions.Values.Where(session => session.UserId == userId))
            session.Revoke(now);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<UserSession>> ListActiveAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<UserSession>>(
            [.. Sessions.Values
                .Where(session => session.UserId == userId && session.IsActive(now))
                .OrderByDescending(session => session.LastRotatedAt)]);

    private readonly List<EmailVerificationChallenge> _stagedChallenges = [];
    private readonly List<(EmailAccount Account, ExternalIdentity Identity)> _stagedAccounts = [];

    public Dictionary<Guid, EmailVerificationChallenge> Challenges { get; } = [];

    public Dictionary<string, EmailAccount> Accounts { get; } = [];

    public Dictionary<ExternalIdentity, Guid> Mappings { get; } = [];

    public int SaveCount { get; private set; }

    public bool FailNextSave { get; set; }

    public Task AddAsync(EmailVerificationChallenge challenge, CancellationToken cancellationToken = default)
    {
        _stagedChallenges.Add(challenge);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EmailVerificationChallenge>> GetIssuedSinceAsync(EmailAddress email, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<EmailVerificationChallenge>>(
            [.. Challenges.Values.Where(challenge => challenge.Email == email && challenge.IssuedAt >= since).OrderByDescending(challenge => challenge.IssuedAt)]);

    public async Task<int> CountIssuedSinceAsync(EmailAddress email, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        int count = Challenges.Values.Count(challenge => challenge.Email == email && challenge.IssuedAt >= since);

        // Lets requests at the same moment go on, as a database would, unless they wait for each other.
        await Task.Yield();
        return count;
    }

    public Task<int> CountUnusedByNewAddressesSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Challenges.Values.Count(
                challenge => challenge is { DeliveryFailed: false, ConsumedAt: null } &&
                    challenge.IssuedAt >= since &&
                    !Accounts.ContainsKey(challenge.Email.Value)));

    public Task UpdateAsync(EmailVerificationChallenge challenge, CancellationToken cancellationToken = default)
    {
        _stagedChallenges.Add(challenge);
        return Task.CompletedTask;
    }

    public Task<EmailAccount?> FindAsync(EmailAddress email, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.GetValueOrDefault(email.Value));

    public Task AddAsync(EmailAccount account, ExternalIdentity tokenIdentity, CancellationToken cancellationToken = default)
    {
        _stagedAccounts.Add((account, tokenIdentity));
        return Task.CompletedTask;
    }

    public Task<EmailAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.Values.SingleOrDefault(account => account.UserId == userId));

    private readonly List<(EmailAccount Account, EmailAddress NewEmail)> _stagedNumbers = [];

    public Task ChangeEmailAsync(EmailAccount account, EmailAddress newEmail, CancellationToken cancellationToken = default)
    {
        _stagedNumbers.Add((account, newEmail));
        return Task.CompletedTask;
    }

    public Task<int> DeleteChallengesIssuedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default) =>
        Task.FromResult(Delete(Challenges, challenge => challenge.IssuedAt < cutoff, limit));

    public Task<int> DeleteSessionsEndedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default) =>
        Task.FromResult(Delete(Sessions, session => session.ExpiresAt < cutoff || session.RevokedAt < cutoff, limit));

    /// <summary>Number of deletions each retention call made, in order.</summary>
    public List<int> RetentionBatches { get; } = [];

    private int Delete<T>(Dictionary<Guid, T> rows, Func<T, bool> stale, int limit)
    {
        Guid[] ids = [.. rows.Where(row => stale(row.Value)).Select(row => row.Key).Take(limit)];
        foreach (Guid id in ids)
            rows.Remove(id);

        RetentionBatches.Add(ids.Length);
        return ids.Length;
    }

    private readonly Lock _gate = new();
    private Task _previous = Task.CompletedTask;

    public async Task<Result<T>> ExecuteAloneAsync<T>(EmailAddress email, Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default)
    {
        var finished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task previous;
        lock (_gate)
            (previous, _previous) = (_previous, finished.Task);

        await previous;
        try
        {
            return await operation(cancellationToken);
        }
        finally
        {
            finished.SetResult();
        }
    }

    public Task<bool> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        SaveCount++;

        if (FailNextSave)
        {
            FailNextSave = false;
            _stagedSessions.Clear();
            _stagedChallenges.Clear();
            _stagedAccounts.Clear();
            _stagedNumbers.Clear();
            _completed.Clear();
            return Task.FromResult(false);
        }

        foreach (EmailVerificationChallenge challenge in _stagedChallenges)
            Challenges[challenge.Id] = challenge;

        foreach (UserSession session in _stagedSessions)
            Sessions[session.Id] = session;
        _stagedSessions.Clear();

        foreach ((EmailAccount account, ExternalIdentity identity) in _stagedAccounts)
        {
            Accounts[account.Email.Value] = account;
            Mappings[identity] = account.UserId;
        }

        foreach ((EmailAccount account, EmailAddress newEmail) in _stagedNumbers)
        {
            Accounts.Remove(account.Email.Value);
            Accounts[newEmail.Value] = account.WithEmail(newEmail);
        }

        foreach (EmailTransfer transfer in _completed)
            Transfers.Remove(transfer.UserId);

        _completed.Clear();
        _stagedNumbers.Clear();
        _stagedChallenges.Clear();
        _stagedAccounts.Clear();
        return Task.FromResult(true);
    }
}
