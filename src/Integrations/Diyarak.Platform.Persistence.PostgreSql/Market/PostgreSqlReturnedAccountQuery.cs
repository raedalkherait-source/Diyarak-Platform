using Diyarak.Market.Application.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlReturnedAccountQuery(PlatformDbContext context) : IReturnedAccountQuery
{
    public async Task<IReadOnlyList<Guid>> ListAsync(int take, CancellationToken cancellationToken = default) =>
        await context.ErasedAccounts.AsNoTracking()
            .Select(erased => erased.UserId)
            .Where(userId =>
                context.EmailAccounts.Any(account => account.UserId == userId) ||
                context.ExternalIdentityMappings.Any(mapping => mapping.UserId == userId))
            .OrderBy(userId => userId)
            .Take(take)
            .ToListAsync(cancellationToken);
}
