using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class PostgreSqlIdentityUnitOfWork
    : IIdentityUnitOfWork
{
    private const string UniqueViolationSqlState = "23505";

    private readonly PlatformDbContext _context;

    public PostgreSqlIdentityUnitOfWork(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<bool> SaveChangesAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return false;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is Npgsql.PostgresException { SqlState: UniqueViolationSqlState })
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }

    public async Task<Result<T>> ExecuteAloneAsync<T>(
        PhoneNumber phoneNumber,
        Func<CancellationToken, Task<Result<T>>> operation,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(phoneNumber);
        ArgumentNullException.ThrowIfNull(operation);
        bool retry = false;

        return await _context.Database.CreateExecutionStrategy().ExecuteAsync(
            async () =>
            {
                // What the failed attempt added is not in the database, and would be added again.
                if (retry)
                    _context.ChangeTracker.Clear();
                retry = true;

                // Without a commit, disposing the transaction undoes it.
                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
                await AdvisoryLock.HoldAsync(_context, $"identity.phone:{phoneNumber.Value}", cancellationToken);

                Result<T> result = await operation(cancellationToken);
                if (result.IsSuccess)
                    await transaction.CommitAsync(cancellationToken);
                return result;
            });
    }
}
