using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql;

/// <summary>
/// Makes requests that count something before adding to it go one after another (ADR-0133). Without
/// it, requests at the same moment all count before any of them has added.
/// </summary>
internal static class AdvisoryLock
{
    /// <summary>Waits for other transactions with the same subject, and holds off later ones until this one ends.</summary>
    internal static async Task HoldAsync(PlatformDbContext context, string subject, CancellationToken cancellationToken)
    {
        if (context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("The lock would end at once without a transaction.");

        await context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({subject}, 0))",
            cancellationToken);
    }

    internal static Task HoldPublisherAsync(PlatformDbContext context, Guid publisherUserId, CancellationToken cancellationToken) =>
        HoldAsync(context, $"market.publisher:{publisherUserId:D}", cancellationToken);
}
