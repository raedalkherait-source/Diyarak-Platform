using Diyarak.Platform.Identity.Application;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>
/// Deletes stale challenges and ended sessions in batches (ADR-0097). Several API instances may run
/// it at once: when another one deleted the same rows first, the batch is given up and reported as
/// zero, and that instance carries on.
/// </summary>
internal sealed class PostgreSqlSignInDataRetentionStore(PlatformDbContext context) : ISignInDataRetentionStore
{
    public async Task<int> DeleteChallengesIssuedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default)
    {
        List<EmailVerificationChallengeRecord> stale = await context.EmailVerificationChallenges
            .Where(challenge => challenge.IssuedAt < cutoff)
            .OrderBy(challenge => challenge.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return await DeleteAsync(stale, cancellationToken);
    }

    public async Task<int> DeleteSessionsEndedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default)
    {
        List<UserSessionRecord> ended = await context.UserSessions
            .Where(session => session.ExpiresAt < cutoff || session.RevokedAt < cutoff)
            .OrderBy(session => session.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return await DeleteAsync(ended, cancellationToken);
    }

    public async Task<int> DeleteTransfersRequestedBeforeAsync(DateTimeOffset cutoff, int limit, CancellationToken cancellationToken = default)
    {
        List<EmailTransferRecord> stale = await context.EmailTransfers
            .Where(transfer => transfer.RequestedAt < cutoff)
            .OrderBy(transfer => transfer.UserId)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return await DeleteAsync(stale, cancellationToken);
    }

    // Removed through the change tracker, so a batch with a row another request changed meanwhile is left for the next run.
    private async Task<int> DeleteAsync<TRecord>(List<TRecord> records, CancellationToken cancellationToken)
        where TRecord : class
    {
        if (records.Count == 0)
            return 0;

        context.RemoveRange(records);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return records.Count;
        }
        catch (DbUpdateConcurrencyException)
        {
            context.ChangeTracker.Clear();
            return 0;
        }
    }
}
