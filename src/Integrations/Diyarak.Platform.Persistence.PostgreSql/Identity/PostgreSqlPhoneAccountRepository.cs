using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class PostgreSqlPhoneAccountRepository
    : IPhoneAccountRepository
{
    private readonly PlatformDbContext _context;

    public PostgreSqlPhoneAccountRepository(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<PhoneAccount?> FindAsync(
        PhoneNumber phoneNumber,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(phoneNumber);

        PhoneAccountRecord? record =
            await _context.PhoneAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    account => account.PhoneNumber == phoneNumber.Value,
                    cancellationToken);

        return ToAccount(record);
    }

    public async Task<PhoneAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        ToAccount(await _context.PhoneAccounts.AsNoTracking().SingleOrDefaultAsync(account => account.UserId == userId, cancellationToken));

    public async Task ChangeNumberAsync(PhoneAccount account, PhoneNumber newNumber, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(newNumber);

        // The number is the key, so the account gets a new row. A change at the same moment took the old one away.
        _context.PhoneAccounts.Remove(ToRecord(account));
        _context.PhoneAccounts.Add(ToRecord(account.WithNumber(newNumber)));

        // A contractor's profile that shows the account's number goes on showing it (ADR-0195).
        string oldNumber = account.PhoneNumber.Value;
        MarketContractorRecord? contractor = await _context.MarketContractors
            .SingleOrDefaultAsync(profile => profile.OwnerUserId == account.UserId && profile.Phone == oldNumber, cancellationToken);
        if (contractor is not null)
        {
            contractor.Phone = newNumber.Value;
            contractor.Version++;
        }
    }

    public Task AddAsync(
        PhoneAccount account,
        ExternalIdentity tokenIdentity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(tokenIdentity);

        _context.PhoneAccounts.Add(ToRecord(account));

        _context.ExternalIdentityMappings.Add(
            new ExternalIdentityMappingRecord
            {
                Issuer = tokenIdentity.Issuer,
                Subject = tokenIdentity.Subject,
                UserId = account.UserId,
            });

        return Task.CompletedTask;
    }

    private static PhoneAccount? ToAccount(PhoneAccountRecord? record) =>
        record is null ? null : new PhoneAccount(PhoneNumber.Create(record.PhoneNumber), record.UserId, record.CreatedAt);

    private static PhoneAccountRecord ToRecord(PhoneAccount account) =>
        new()
        {
            PhoneNumber = account.PhoneNumber.Value,
            UserId = account.UserId,
            CreatedAt = account.CreatedAt,
        };
}
