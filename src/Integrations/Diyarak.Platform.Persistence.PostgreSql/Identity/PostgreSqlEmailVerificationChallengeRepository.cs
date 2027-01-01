using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class PostgreSqlEmailVerificationChallengeRepository
    : IEmailVerificationChallengeRepository
{
    private readonly PlatformDbContext _context;

    public PostgreSqlEmailVerificationChallengeRepository(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public Task AddAsync(
        EmailVerificationChallenge challenge,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(challenge);

        _context.EmailVerificationChallenges.Add(ToRecord(challenge));
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyList<EmailVerificationChallenge>> GetIssuedSinceAsync(
        EmailAddress email,
        DateTimeOffset since,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        // Tracked on purpose: UpdateAsync compares the concurrency tokens against the values
        // observed here, so a concurrent consumption between load and save is detected.
        List<EmailVerificationChallengeRecord> records =
            await _context.EmailVerificationChallenges
                .Where(challenge => challenge.Email == email.Value && challenge.IssuedAt >= since)
                .OrderByDescending(challenge => challenge.IssuedAt)
                .ThenByDescending(challenge => challenge.Id)
                .ToListAsync(cancellationToken);

        return [.. records.Select(ToDomain)];
    }

    public Task<int> CountIssuedSinceAsync(
        EmailAddress email,
        DateTimeOffset since,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);

        return _context.EmailVerificationChallenges
            .AsNoTracking()
            .CountAsync(
                challenge =>
                    challenge.Email == email.Value &&
                    challenge.IssuedAt >= since,
                cancellationToken);
    }

    public Task<int> CountUnusedByNewAddressesSinceAsync(
        DateTimeOffset since,
        CancellationToken cancellationToken = default) =>
        _context.EmailVerificationChallenges
            .AsNoTracking()
            .UnusedByNewAddresses(_context)
            .CountAsync(challenge => challenge.IssuedAt >= since, cancellationToken);

    public Task UpdateAsync(
        EmailVerificationChallenge challenge,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(challenge);

        EmailVerificationChallengeRecord record =
            _context.EmailVerificationChallenges.Local
                .SingleOrDefault(candidate => candidate.Id == challenge.Id)
            ?? throw new InvalidOperationException(
                "The verification challenge must be loaded through this repository before it is updated.");

        _context.Entry(record).CurrentValues.SetValues(ToRecord(challenge));
        return Task.CompletedTask;
    }

    private static EmailVerificationChallengeRecord ToRecord(
        EmailVerificationChallenge challenge) =>
        new()
        {
            Id = challenge.Id,
            Email = challenge.Email.Value,
            CodeHash = challenge.CodeHash,
            IssuedAt = challenge.IssuedAt,
            ExpiresAt = challenge.ExpiresAt,
            FailedAttempts = challenge.FailedAttempts,
            ConsumedAt = challenge.ConsumedAt,
            DeliveryFailed = challenge.DeliveryFailed,
            AddressRefused = challenge.AddressRefused,
        };

    private static EmailVerificationChallenge ToDomain(
        EmailVerificationChallengeRecord record) =>
        EmailVerificationChallenge.Restore(
            record.Id,
            EmailAddress.Create(record.Email),
            record.CodeHash,
            record.IssuedAt,
            record.ExpiresAt,
            record.FailedAttempts,
            record.ConsumedAt,
            record.DeliveryFailed,
            record.AddressRefused);
}
