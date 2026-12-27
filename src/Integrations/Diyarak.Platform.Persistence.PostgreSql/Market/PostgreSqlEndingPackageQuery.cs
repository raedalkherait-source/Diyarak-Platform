using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlEndingPackageQuery(PlatformDbContext context) : IEndingPackageQuery
{
    public async Task<IReadOnlyList<Guid>> ListUnannouncedAsync(
        DateTimeOffset now,
        DateTimeOffset endingBefore,
        DateTimeOffset assignedBefore,
        int take,
        CancellationToken cancellationToken = default) =>
        await context.MarketAgencyPackages.AsNoTracking()
            .Where(package =>
                !package.IsRevoked && package.ExpiresAt > now && package.ExpiresAt <= endingBefore &&
                package.CreatedAt < assignedBefore &&
                !context.MarketAgencyPackages.Any(other =>
                    other.AgencyId == package.AgencyId && !other.IsRevoked &&
                    ((other.ExpiresAt > package.ExpiresAt && other.ListingQuota >= package.ListingQuota) ||
                        (other.ExpiresAt == package.ExpiresAt && other.ListingQuota > package.ListingQuota))) &&
                !context.MarketOwnerNotices.Any(notice =>
                    notice.SubjectId == package.Id && notice.Kind == (int)OwnerNoticeKind.AgencyPackageEnding))
            .OrderBy(package => package.ExpiresAt)
            .ThenBy(package => package.Id)
            .Select(package => package.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
}
