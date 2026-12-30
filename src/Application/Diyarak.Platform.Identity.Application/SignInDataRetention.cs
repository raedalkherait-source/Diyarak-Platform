namespace Diyarak.Platform.Identity.Application;

/// <summary>Deletes sign-in data that no request can use any more (ADR-0097). Each call commits on its own.</summary>
public interface ISignInDataRetentionStore
{
    /// <summary>Deletes up to <paramref name="limit"/> verification challenges issued before <paramref name="cutoff"/>.</summary>
    /// <returns>The number deleted.</returns>
    public Task<int> DeleteChallengesIssuedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes up to <paramref name="limit"/> sessions that expired or were signed out before
    /// <paramref name="cutoff"/>.
    /// </summary>
    /// <returns>The number deleted.</returns>
    public Task<int> DeleteSessionsEndedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default);

    /// <summary>Deletes up to <paramref name="limit"/> transfers to another address requested before <paramref name="cutoff"/> (ADR-0270).</summary>
    /// <returns>The number deleted.</returns>
    public Task<int> DeleteTransfersRequestedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default);
}

public sealed record SignInDataPurge(int Challenges, int Sessions, int Transfers = 0);

/// <summary>
/// Deletes verification codes and ended sessions a day after they stopped working, so email addresses
/// that never became accounts, and old devices, are not kept (ADR-0097).
/// </summary>
public sealed class PurgeStaleSignInDataUseCase(ISignInDataRetentionStore store, TimeProvider timeProvider)
{
    /// <summary>
    /// A code works for <see cref="RequestEmailVerificationUseCase.CodeLifetime"/>, and the request
    /// limit counts codes of the last <see cref="RequestEmailVerificationUseCase.ThrottleWindow"/>.
    /// </summary>
    public static readonly TimeSpan ChallengeRetention = TimeSpan.FromDays(1);

    /// <summary>An expired or signed-out session refreshes no token: a deleted one is refused the same way.</summary>
    public static readonly TimeSpan EndedSessionRetention = TimeSpan.FromDays(1);

    /// <summary>Rows per statement, so a backlog is deleted in short transactions.</summary>
    public const int BatchSize = 1_000;

    public async Task<SignInDataPurge> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = timeProvider.GetUtcNow();

        int challenges = await DeleteInBatchesAsync(
            limit => store.DeleteChallengesIssuedBeforeAsync(now - ChallengeRetention, limit, cancellationToken));
        int sessions = await DeleteInBatchesAsync(
            limit => store.DeleteSessionsEndedBeforeAsync(now - EndedSessionRetention, limit, cancellationToken));
        int transfers = await DeleteInBatchesAsync(
            limit => store.DeleteTransfersRequestedBeforeAsync(now - EmailTransfer.Lifetime, limit, cancellationToken));

        return new SignInDataPurge(challenges, sessions, transfers);
    }

    private static async Task<int> DeleteInBatchesAsync(Func<int, Task<int>> deleteBatch)
    {
        int total = 0;
        int deleted;

        do
        {
            deleted = await deleteBatch(BatchSize);
            total += deleted;
        }
        while (deleted == BatchSize);

        return total;
    }
}
