using Diyarak.Market.Application.Agencies;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlAgencyModerationQuery(PlatformDbContext db) : IAgencyModerationQuery
{
    public async Task<AgencyForModerationPage> SearchAsync(
        string? nameContains,
        string? ownerPhoneNumber,
        DateTimeOffset now,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        // One extra row tells whether another page exists.
        List<Row> rows = await Project(
                Filter(nameContains, ownerPhoneNumber)
                    .OrderBy(agency => agency.Name)
                    .ThenBy(agency => agency.Id)
                    .Skip(skip)
                    .Take(take + 1),
                now)
            .ToListAsync(cancellationToken);

        return new AgencyForModerationPage([.. rows.Take(take).Select(ToItem)], rows.Count > take);
    }

    public async Task<AgencyForModeration?> FindAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        Row? row = await Project(db.MarketAgencies.AsNoTracking().Where(agency => agency.Id == agencyId), now)
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : ToItem(row);
    }

    /// <summary>The agencies matching a search, before ordering and paging.</summary>
    internal IQueryable<MarketAgencyRecord> Filter(string? nameContains, string? ownerPhoneNumber)
    {
        IQueryable<MarketAgencyRecord> agencies = db.MarketAgencies.AsNoTracking();

        if (ownerPhoneNumber is not null)
        {
            // Phone numbers are the phone accounts' primary key, so this is an index lookup.
            return agencies.Where(agency => db.PhoneAccounts.Any(
                account => account.PhoneNumber == ownerPhoneNumber && account.UserId == agency.OwnerUserId));
        }

        if (nameContains is not null)
        {
            string pattern = $"%{PostgreSqlPublishedListingQuery.EscapeLikePattern(nameContains)}%";
            return agencies.Where(agency => EF.Functions.ILike(agency.Name, pattern, @"\"));
        }

        return agencies;
    }

    private IQueryable<Row> Project(IQueryable<MarketAgencyRecord> agencies, DateTimeOffset now) =>
        agencies.Select(agency => new Row
        {
            Agency = agency,
            OwnerPhoneNumber = db.PhoneAccounts
                .Where(account => account.UserId == agency.OwnerUserId)
                .OrderBy(account => account.CreatedAt)
                .Select(account => account.PhoneNumber)
                .FirstOrDefault(),
            // The same package GetListingQuotaUseCase uses: active, largest quota first (ADR-0182).
            ActivePackage = db.MarketAgencyPackages
                .Where(package => package.AgencyId == agency.Id && !package.IsRevoked && package.ExpiresAt > now)
                .OrderByDescending(package => package.ListingQuota)
                .ThenByDescending(package => package.ExpiresAt)
                .FirstOrDefault(),
        });

    private static AgencyForModeration ToItem(Row row) =>
        new(
            PostgreSqlAgencyRepository.ToDomain(row.Agency),
            row.OwnerPhoneNumber,
            row.ActivePackage is null ? null : PostgreSqlAgencyPackageRepository.ToDomain(row.ActivePackage));

    private sealed class Row
    {
        public required MarketAgencyRecord Agency { get; init; }

        public string? OwnerPhoneNumber { get; init; }

        public MarketAgencyPackageRecord? ActivePackage { get; init; }
    }
}
