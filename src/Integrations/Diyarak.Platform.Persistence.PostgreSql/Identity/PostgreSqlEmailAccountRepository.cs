using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class PostgreSqlEmailAccountRepository
    : IEmailAccountRepository
{
    private readonly PlatformDbContext _context;

    public PostgreSqlEmailAccountRepository(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<EmailAccount?> FindAsync(
        EmailAddress email,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        EmailAccountRecord? record =
            await _context.EmailAccounts
                .AsNoTracking()
                .SingleOrDefaultAsync(
                    account => account.Email == email.Value,
                    cancellationToken);

        return ToAccount(record);
    }

    public async Task<EmailAccount?> FindByUserAsync(Guid userId, CancellationToken cancellationToken = default) =>
        ToAccount(await _context.EmailAccounts.AsNoTracking().SingleOrDefaultAsync(account => account.UserId == userId, cancellationToken));

    public Task ChangeEmailAsync(EmailAccount account, EmailAddress newEmail, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(newEmail);

        // The address is the key, so the account gets a new row. A change at the same moment took the old one away.
        _context.EmailAccounts.Remove(ToRecord(account));
        _context.EmailAccounts.Add(ToRecord(account.WithEmail(newEmail)));

        return Task.CompletedTask;
    }

    public Task AddAsync(
        EmailAccount account,
        ExternalIdentity tokenIdentity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(tokenIdentity);

        _context.EmailAccounts.Add(ToRecord(account));

        _context.ExternalIdentityMappings.Add(
            new ExternalIdentityMappingRecord
            {
                Issuer = tokenIdentity.Issuer,
                Subject = tokenIdentity.Subject,
                UserId = account.UserId,
            });

        return Task.CompletedTask;
    }

    private static EmailAccount? ToAccount(EmailAccountRecord? record) =>
        record is null ? null : new EmailAccount(EmailAddress.Create(record.Email), record.UserId, record.CreatedAt);

    private static EmailAccountRecord ToRecord(EmailAccount account) =>
        new()
        {
            Email = account.Email.Value,
            UserId = account.UserId,
            CreatedAt = account.CreatedAt,
        };
}
