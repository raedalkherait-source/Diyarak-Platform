using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>Email accounts are created when an address is verified, so every row is a verified address.</summary>
internal sealed class PostgreSqlAccountDirectory(PlatformDbContext context) : IAccountDirectory
{
    public async Task<Guid?> FindUserIdAsync(EmailAddress email, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        return await context.EmailAccounts.AsNoTracking()
            .Where(account => account.Email == email.Value)
            .Select(account => (Guid?)account.UserId)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
