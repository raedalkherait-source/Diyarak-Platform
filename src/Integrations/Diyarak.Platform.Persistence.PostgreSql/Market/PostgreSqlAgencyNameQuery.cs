using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlAgencyNameQuery(PlatformDbContext db) : IAgencyNameQuery
{
    public async Task<IReadOnlyList<NamedAgency>> ListAsync(bool verifiedOnly, CancellationToken cancellationToken = default)
    {
        IQueryable<MarketAgencyRecord> agencies = db.MarketAgencies.AsNoTracking();
        if (verifiedOnly)
            agencies = agencies.Where(agency => agency.VerificationStatus == (int)AgencyVerificationStatus.Verified);

        return await agencies
            .OrderBy(agency => agency.Name)
            .ThenBy(agency => agency.Id)
            .Select(agency => new NamedAgency(
                agency.Id,
                agency.Name,
                agency.City,
                (AgencyVerificationStatus)agency.VerificationStatus,
                agency.SuspensionReason != null))
            .ToListAsync(cancellationToken);
    }
}
