using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlAgencyReportRepository(PlatformDbContext db) : IAgencyReportRepository
{
    public async Task AddAsync(AgencyReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        db.MarketAgencyReports.Add(new MarketAgencyReportRecord
        {
            Id = report.Id,
            AgencyId = report.AgencyId,
            Reason = (int)report.Reason,
            Comment = report.Comment,
            CreatedAt = report.CreatedAt,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CountRecentAsync(Guid agencyId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.MarketAgencyReports.AsNoTracking()
            .CountAsync(report => report.AgencyId == agencyId && report.CreatedAt >= since, cancellationToken);

    public async Task<int> DeleteByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default)
    {
        List<MarketAgencyReportRecord> open = await db.MarketAgencyReports
            .Where(report => report.AgencyId == agencyId)
            .ToListAsync(cancellationToken);
        db.MarketAgencyReports.RemoveRange(open);
        await db.SaveChangesAsync(cancellationToken);
        return open.Count;
    }

    public async Task<ReportedAgencyPage> ListAsync(
        AgencyModerationFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IQueryable<MarketAgencyRecord> agencies = db.MarketAgencies.AsNoTracking();
        IQueryable<MarketAgencyReportRecord> reports = db.MarketAgencyReports.AsNoTracking();

        agencies = filter switch
        {
            AgencyModerationFilter.Reported => agencies
                .Where(agency => agency.SuspensionReason == null && agency.ReviewRequestedAt == null && reports.Any(report => report.AgencyId == agency.Id))
                .OrderBy(agency => reports.Where(report => report.AgencyId == agency.Id).Min(report => report.CreatedAt))
                .ThenBy(agency => agency.Id),
            AgencyModerationFilter.Pending => agencies
                .Where(agency => agency.ReviewRequestedAt != null && agency.SuspensionReason == null)
                .OrderBy(agency => agency.ReviewRequestedAt)
                .ThenBy(agency => agency.Id),
            AgencyModerationFilter.Suspended => agencies
                .Where(agency => agency.SuspensionReason != null)
                .OrderBy(agency => agency.ReviewRequestedAt == null)
                .ThenBy(agency => agency.ReviewRequestedAt)
                .ThenBy(agency => agency.Name)
                .ThenBy(agency => agency.Id),
            _ => agencies
                .Where(agency => agency.ReviewRequestedAt != null ||
                    (agency.SuspensionReason == null && reports.Any(report => report.AgencyId == agency.Id)))
                .OrderBy(agency => agency.Name)
                .ThenBy(agency => agency.Id),
        };

        // One extra row tells whether another page exists.
        var rows = await agencies
            .Skip(skip)
            .Take(take + 1)
            .Select(agency => new
            {
                Record = agency,
                ReportCount = reports.Count(report => report.AgencyId == agency.Id),
                Latest = reports
                    .Where(report => report.AgencyId == agency.Id)
                    .OrderByDescending(report => report.CreatedAt)
                    .ThenByDescending(report => report.Id)
                    .Take(ReportedAgency.MaximumReportsShown)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return new ReportedAgencyPage(
            [.. rows.Take(take).Select(row => new ReportedAgency(
                PostgreSqlAgencyRepository.ToDomain(row.Record),
                row.ReportCount,
                [.. row.Latest.Select(report => new AgencyReport(
                    report.Id,
                    report.AgencyId,
                    (AgencyReportReason)report.Reason,
                    report.Comment,
                    report.CreatedAt))]))],
            rows.Count > take);
    }
}
