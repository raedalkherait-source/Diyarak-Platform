using Diyarak.Market.Application;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class PostgreSqlAccountEmailLookup(PlatformDbContext context) : IAccountEmailLookup
{
    public async Task<EmailAddress?> FindEmailAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        string? email = await context.EmailAccounts.AsNoTracking()
            .Where(account => account.UserId == userId)
            .Select(account => account.Email)
            .SingleOrDefaultAsync(cancellationToken);

        return email is null ? null : EmailAddress.Create(email);
    }
}
