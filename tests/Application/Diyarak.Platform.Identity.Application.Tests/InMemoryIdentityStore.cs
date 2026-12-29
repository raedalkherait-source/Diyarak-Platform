using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application.Tests;

internal sealed class CapturingOtpSender : IOtpSender
{
    public List<(PhoneNumber Phone, string Code)> Sent { get; } = [];

    public bool Fail { get; set; }

    /// <summary>Whether the last message could be cancelled with its request.</summary>
    public bool Cancellable { get; private set; }

    public Task SendAsync(PhoneNumber phoneNumber, string code, CancellationToken cancellationToken = default)
    {
        Cancellable = cancellationToken.CanBeCanceled;
        if (Fail)
            throw new OtpDeliveryException("gateway down");

        lock (Sent)
            Sent.Add((phoneNumber, code));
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
    : IPhoneVerificationChallengeRepository,
      IPhoneAccountRepository,
      IIdentityUnitOfWork,
      IUserSessionRepository,
      IPhoneTransferRepository,
      ISignInDataRetentionStore
{
    public Dictionary<Guid, PhoneTransfer> Transfers { get; } = [];

    private readonly List<PhoneTransfer> _completed = [];

    public Task<PhoneTransfer?> FindForNumberAsync(PhoneNumber newNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(Transfers.Values.SingleOrDefault(transfer => transfer.NewNumber == newNumber));

    public Task CompleteAsync(PhoneTransfer transfer, CancellationToken cancellationToken = default)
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

    private readonly List<PhoneVerificationChallenge> _stagedChallenges = [];
    private readonly List<(PhoneAccount Account, ExternalIdentity Identity)> _stagedAccounts = [];

    public Dictionary<Guid, PhoneVerificationChallenge> Challenges { get; } = [];

    public Dictionary<string, PhoneAccount> Accounts { get; } = [];

    public Dictionary<ExternalIdentity, Guid> Mappings { get; } = [];

    public int SaveCount { get; private set; }

    public bool FailNextSave { get; set; }

    public Task AddAsync(PhoneVerificationChallenge challenge, CancellationToken cancellationToken = default)
    {
        _stagedChallenges.Add(challenge);
        return Task.CompletedTask;
    }

    public Task<PhoneVerificationChallenge?> GetLatestAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Challenges.Values
                .Where(challenge => challenge.PhoneNumber == phoneNumber)
                .OrderByDescending(challenge => challenge.IssuedAt)
                .FirstOrDefault());

    public async Task<int> CountIssuedSinceAsync(PhoneNumber phoneNumber, DateTimeOffset since, CancellationToken cancellationToken = default)
    {
        int count = Challenges.Values.Count(challenge => challenge.PhoneNumber == phoneNumber && challenge.IssuedAt >= since);

        // Lets requests at the same moment go on, as a database would, unless they wait for each other.
        await Task.Yield();
        return count;
    }

    public Task<int> CountUnusedByNewNumbersSinceAsync(DateTimeOffset since, CancellationToken cancellationToken = default) =>
        Task.FromResult(
            Challenges.Values.Count(
                challenge => challenge is { DeliveryFailed: false, ConsumedAt: null } &&
                    challenge.IssuedAt >= since &&
                    !Accounts.ContainsKey(challenge.PhoneNumber.Value)));

    public Task UpdateAsync(PhoneVerificationChallenge challenge, CancellationToken cancellationToken = default)
    {
        _stagedChallenges.Add(challenge);
        return Task.CompletedTask;
    }

    public Task<PhoneAccount?> FindAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.GetValueOrDefault(phoneNumber.Value));

    public Task AddAsync(PhoneAccount account, ExternalIdentity tokenIdentity, CancellationToken cancellationToken = default)
    {
        _stagedAccounts.Add((account, tokenIdentity));
        return Task.CompletedTask;
    }

    public Task<PhoneAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.Values.SingleOrDefault(account => account.UserId == userId));

    private readonly List<(PhoneAccount Account, PhoneNumber NewNumber)> _stagedNumbers = [];

    public Task ChangeNumberAsync(PhoneAccount account, PhoneNumber newNumber, CancellationToken cancellationToken = default)
    {
        _stagedNumbers.Add((account, newNumber));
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

    public async Task<Result<T>> ExecuteAloneAsync<T>(PhoneNumber phoneNumber, Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default)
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

        foreach (PhoneVerificationChallenge challenge in _stagedChallenges)
            Challenges[challenge.Id] = challenge;

        foreach (UserSession session in _stagedSessions)
            Sessions[session.Id] = session;
        _stagedSessions.Clear();

        foreach ((PhoneAccount account, ExternalIdentity identity) in _stagedAccounts)
        {
            Accounts[account.PhoneNumber.Value] = account;
            Mappings[identity] = account.UserId;
        }

        foreach ((PhoneAccount account, PhoneNumber newNumber) in _stagedNumbers)
        {
            Accounts.Remove(account.PhoneNumber.Value);
            Accounts[newNumber.Value] = account.WithNumber(newNumber);
        }

        foreach (PhoneTransfer transfer in _completed)
            Transfers.Remove(transfer.UserId);

        _completed.Clear();
        _stagedNumbers.Clear();
        _stagedChallenges.Clear();
        _stagedAccounts.Clear();
        return Task.FromResult(true);
    }
}
