using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

/// <summary>Phone accounts are created when a number is verified, so every row is a verified number.</summary>
internal sealed class PostgreSqlVerifiedPhoneDirectory(PlatformDbContext context) : IVerifiedPhoneDirectory
{
    public async Task<Guid?> FindUserIdAsync(PhoneNumber phoneNumber, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(phoneNumber);

        return await context.PhoneAccounts.AsNoTracking()
            .Where(account => account.PhoneNumber == phoneNumber.Value)
            .Select(account => (Guid?)account.UserId)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
