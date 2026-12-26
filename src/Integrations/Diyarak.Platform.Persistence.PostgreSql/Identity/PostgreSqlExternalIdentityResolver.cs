using Diyarak.Platform.Identity;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Identity;

internal sealed class PostgreSqlExternalIdentityResolver
    : IExternalIdentityResolver
{
    private readonly PlatformDbContext _context;

    public PostgreSqlExternalIdentityResolver(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<Guid?> ResolveUserIdAsync(
        ExternalIdentity identity,
        Guid? sessionId = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);

        Guid? userId =
            await _context.ExternalIdentityMappings
                .AsNoTracking()
                .Where(
                    mapping =>
                        mapping.Issuer == identity.Issuer &&
                        mapping.Subject == identity.Subject &&
                        // Only sessions known to have ended count: an outside provider's tokens name its own.
                        !_context.UserSessions.Any(
                            session => session.Id == sessionId && session.RevokedAt != null))
                .Select(mapping => (Guid?)mapping.UserId)
                .SingleOrDefaultAsync(cancellationToken);

        if (userId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "An external identity mapping resolved to an empty internal user identifier.");
        }

        return userId;
    }
}
