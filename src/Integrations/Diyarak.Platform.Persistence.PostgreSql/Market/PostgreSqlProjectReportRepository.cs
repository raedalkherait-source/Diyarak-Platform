using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlProjectReportRepository(PlatformDbContext db) : IProjectReportRepository
{
    public async Task AddAsync(ProjectReport report, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        db.MarketProjectReports.Add(new MarketProjectReportRecord
        {
            Id = report.Id,
            ProjectId = report.ProjectId,
            Reason = (int)report.Reason,
            Comment = report.Comment,
            CreatedAt = report.CreatedAt,
        });
        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<int> CountRecentAsync(Guid projectId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
        db.MarketProjectReports.AsNoTracking()
            .CountAsync(report => report.ProjectId == projectId && report.CreatedAt >= since, cancellationToken);

    public async Task<int> DeleteByProjectAsync(Guid projectId, CancellationToken cancellationToken = default)
    {
        List<MarketProjectReportRecord> open = await db.MarketProjectReports
            .Where(report => report.ProjectId == projectId)
            .ToListAsync(cancellationToken);
        db.MarketProjectReports.RemoveRange(open);
        await db.SaveChangesAsync(cancellationToken);
        return open.Count;
    }

    public async Task<ProjectModerationPage> ListAsync(
        ProjectModerationFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IQueryable<MarketOffPlanProjectRecord> projects = db.MarketOffPlanProjects.AsNoTracking();
        IQueryable<MarketProjectReportRecord> reports = db.MarketProjectReports.AsNoTracking();

        // A project that its agency took back itself keeps its reports, and shows them once it is published again.
        projects = filter switch
        {
            ProjectModerationFilter.Reported => projects
                .Where(project => project.IsPublished && reports.Any(report => report.ProjectId == project.Id))
                .OrderBy(project => reports.Where(report => report.ProjectId == project.Id).Min(report => report.CreatedAt))
                .ThenBy(project => project.Id),
            ProjectModerationFilter.Suspended => projects
                .Where(project => project.SuspensionReason != null)
                .OrderBy(project => project.ReviewRequestedAt == null)
                .ThenBy(project => project.ReviewRequestedAt)
                .ThenByDescending(project => project.CreatedAt)
                .ThenBy(project => project.Id),
            ProjectModerationFilter.Pending => projects
                .Where(project => project.ReviewRequestedAt != null && project.SuspensionReason == null)
                .OrderBy(project => project.ReviewRequestedAt)
                .ThenBy(project => project.Id),
            ProjectModerationFilter.Changed => projects
                .Where(project => project.IsPublished && project.ChangedWhat != null && !reports.Any(report => report.ProjectId == project.Id))
                .OrderBy(project => project.ChangedFirstAt)
                .ThenBy(project => project.Id),
            ProjectModerationFilter.Waiting => projects
                .Where(project => project.ReviewRequestedAt != null ||
                    (project.IsPublished && (project.ChangedWhat != null || reports.Any(report => report.ProjectId == project.Id))))
                .OrderBy(project => project.CreatedAt)
                .ThenBy(project => project.Id),
            _ => projects
                .Where(project => project.IsPublished)
                .OrderByDescending(project => project.CreatedAt)
                .ThenBy(project => project.Id),
        };

        // One extra row tells whether another page exists.
        var rows = await projects
            .Skip(skip)
            .Take(take + 1)
            .Select(project => new
            {
                Record = project,
                AgencyName = db.MarketAgencies.Where(agency => agency.Id == project.AgencyId).Select(agency => agency.Name).FirstOrDefault(),
                ReportCount = reports.Count(report => report.ProjectId == project.Id),
                Latest = reports
                    .Where(report => report.ProjectId == project.Id)
                    .OrderByDescending(report => report.CreatedAt)
                    .ThenByDescending(report => report.Id)
                    .Take(ProjectForModeration.MaximumReportsShown)
                    .ToList(),
                PhotoIds = db.MarketProjectPhotos
                    .Where(photo => photo.ListingId == project.Id)
                    .OrderBy(photo => photo.Position)
                    .Select(photo => photo.Id)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return new ProjectModerationPage(
            [.. rows.Take(take).Select(row => new ProjectForModeration(
                PostgreSqlOffPlanProjectRepository.ToDomain(row.Record),
                row.AgencyName ?? string.Empty,
                row.ReportCount,
                [.. row.Latest.Select(report => new ProjectReport(
                    report.Id,
                    report.ProjectId,
                    (ProjectReportReason)report.Reason,
                    report.Comment,
                    report.CreatedAt))],
                row.PhotoIds))],
            rows.Count > take);
    }
}
