using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal static class UniqueInsert
{
    /// <summary>
    /// Whether another request made the same change at the same moment: the row to change or delete
    /// is gone, or the row to add is there (ADR-0160, ADR-0161).
    /// </summary>
    internal static bool LostRace(this DbUpdateException exception) =>
        exception is DbUpdateConcurrencyException ||
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };

    /// <summary>
    /// Inserts one record. Returns <see langword="false"/> when a unique index already holds its
    /// values, such as after a double press on a button: the other request was first (ADR-0160).
    /// </summary>
    internal static async Task<bool> TryInsertAsync<TRecord>(
        this PlatformDbContext context,
        TRecord record,
        CancellationToken cancellationToken)
        where TRecord : class
    {
        context.Add(record);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException exception) when (exception.LostRace())
        {
            return false;
        }
        finally
        {
            context.Entry(record).State = EntityState.Detached;
        }
    }
}
