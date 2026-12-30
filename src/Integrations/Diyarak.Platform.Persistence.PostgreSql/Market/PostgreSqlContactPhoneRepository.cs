using Diyarak.Market.Application;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlContactPhoneRepository(PlatformDbContext context) : IContactPhoneRepository
{
    public async Task<PhoneNumber?> FindContactPhoneAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        string? phone = await context.MarketContactPhones.AsNoTracking()
            .Where(record => record.UserId == userId)
            .Select(record => record.PhoneNumber)
            .SingleOrDefaultAsync(cancellationToken);

        return phone is null ? null : PhoneNumber.Create(phone);
    }

    public Task SetAsync(Guid userId, PhoneNumber phoneNumber, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(phoneNumber);

        return context.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO market.contact_phones (user_id, phone_number) VALUES ({userId}, {phoneNumber.Value})
            ON CONFLICT (user_id) DO UPDATE SET phone_number = excluded.phone_number
            """,
            cancellationToken);
    }
}
