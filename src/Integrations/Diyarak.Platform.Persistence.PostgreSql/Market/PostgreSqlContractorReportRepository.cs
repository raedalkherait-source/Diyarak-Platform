using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlContractorReportRepository(PlatformDbContext db) : IContractorReportRepository
{
    public async Task AddAsync(ContractorReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        db.MarketContractorReports.Add(new MarketContractorReportRecord
        {
            Id = report.Id,
            ContractorId = report.ContractorId,
            Reason = (int)report.Reason,
            Comment = report.Comment,
            CreatedAt = report.CreatedAt,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CountRecentAsync(Guid contractorId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.MarketContractorReports.AsNoTracking()
            .CountAsync(report => report.ContractorId == contractorId && report.CreatedAt >= since, cancellationToken);

    public async Task<int> DeleteByContractorAsync(Guid contractorId, CancellationToken cancellationToken = default)
    {
        List<MarketContractorReportRecord> open = await db.MarketContractorReports
            .Where(report => report.ContractorId == contractorId)
            .ToListAsync(cancellationToken);
        db.MarketContractorReports.RemoveRange(open);
        await db.SaveChangesAsync(cancellationToken);
        return open.Count;
    }

    public async Task<ContractorModerationPage> ListAsync(
        ContractorModerationFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IQueryable<MarketContractorRecord> contractors = db.MarketContractors.AsNoTracking();
        IQueryable<MarketContractorReportRecord> reports = db.MarketContractorReports.AsNoTracking();

        // A contractor that its owner took back keeps its reports, and shows them once it is published again.
        contractors = filter switch
        {
            ContractorModerationFilter.Reported => contractors
                .Where(contractor => contractor.IsPublished && reports.Any(report => report.ContractorId == contractor.Id))
                .OrderBy(contractor => reports.Where(report => report.ContractorId == contractor.Id).Min(report => report.CreatedAt))
                .ThenBy(contractor => contractor.Id),
            ContractorModerationFilter.Suspended => contractors
                .Where(contractor => contractor.SuspensionReason != null)
                .OrderBy(contractor => contractor.ReviewRequestedAt == null)
                .ThenBy(contractor => contractor.ReviewRequestedAt)
                .ThenByDescending(contractor => contractor.CreatedAt)
                .ThenBy(contractor => contractor.Id),
            ContractorModerationFilter.Pending => contractors
                .Where(contractor => contractor.ReviewRequestedAt != null && contractor.SuspensionReason == null)
                .OrderBy(contractor => contractor.ReviewRequestedAt)
                .ThenBy(contractor => contractor.Id),
            ContractorModerationFilter.Changed => contractors
                .Where(contractor => contractor.IsPublished && contractor.ChangedWhat != null && !reports.Any(report => report.ContractorId == contractor.Id))
                .OrderBy(contractor => contractor.ChangedFirstAt)
                .ThenBy(contractor => contractor.Id),
            ContractorModerationFilter.Waiting => contractors
                .Where(contractor => contractor.ReviewRequestedAt != null ||
                    (contractor.IsPublished && (contractor.ChangedWhat != null || reports.Any(report => report.ContractorId == contractor.Id))))
                .OrderBy(contractor => contractor.CreatedAt)
                .ThenBy(contractor => contractor.Id),
            _ => contractors
                .Where(contractor => contractor.IsPublished)
                .OrderByDescending(contractor => contractor.CreatedAt)
                .ThenBy(contractor => contractor.Id),
        };

        // One extra row tells whether another page exists.
        var rows = await contractors
            .Skip(skip)
            .Take(take + 1)
            .Select(contractor => new
            {
                Record = contractor,
                ReportCount = reports.Count(report => report.ContractorId == contractor.Id),
                Latest = reports
                    .Where(report => report.ContractorId == contractor.Id)
                    .OrderByDescending(report => report.CreatedAt)
                    .ThenByDescending(report => report.Id)
                    .Take(ContractorForModeration.MaximumReportsShown)
                    .ToList(),
                PhotoIds = db.MarketContractorPhotos
                    .Where(photo => photo.ListingId == contractor.Id)
                    .OrderBy(photo => photo.Position)
                    .Select(photo => photo.Id)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return new ContractorModerationPage(
            [.. rows.Take(take).Select(row => new ContractorForModeration(
                PostgreSqlContractorRepository.ToDomain(row.Record),
                row.ReportCount,
                [.. row.Latest.Select(report => new ContractorReport(
                    report.Id,
                    report.ContractorId,
                    (ContractorReportReason)report.Reason,
                    report.Comment,
                    report.CreatedAt))],
                row.PhotoIds))],
            rows.Count > take);
    }
}
