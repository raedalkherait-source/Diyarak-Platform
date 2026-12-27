using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// Closes an agency with a single <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>, so
/// either everything goes or nothing does. The agency's version is its concurrency token.
/// </summary>
internal sealed class PostgreSqlAgencyClosureStore
    : IAgencyClosureStore
{
    private readonly PlatformDbContext _context;

    public PostgreSqlAgencyClosureStore(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<bool> TryCloseAsync(
        Guid agencyId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        MarketAgencyRecord? agency = await _context.MarketAgencies
            .SingleOrDefaultAsync(record => record.Id == agencyId, cancellationToken);
        if (agency is null || agency.Version != expectedVersion)
            return false;

        _context.MarketAgencies.Remove(agency);
        List<MarketAgencyPackageRecord> packages = await _context.MarketAgencyPackages
            .Where(package => package.AgencyId == agencyId)
            .ToListAsync(cancellationToken);
        _context.MarketAgencyPackages.RemoveRange(packages);

        List<MarketOffPlanProjectRecord> projects = await _context.MarketOffPlanProjects
            .Where(project => project.AgencyId == agencyId)
            .ToListAsync(cancellationToken);
        _context.MarketOffPlanProjects.RemoveRange(projects);
        List<Guid> projectIds = [.. projects.Select(project => project.Id)];

        // Notices about the agency, its packages and its projects (ADR-0096, ADR-0192): nothing is left to tell, and they
        // point at rows that are going.
        List<Guid> subjectIds = [agencyId, .. packages.Select(package => package.Id), .. projectIds];
        _context.MarketOwnerNotices.RemoveRange(
            await _context.MarketOwnerNotices
                .Where(notice => subjectIds.Contains(notice.SubjectId))
                .ToListAsync(cancellationToken));
        _context.MarketProjectReports.RemoveRange(
            await _context.MarketProjectReports
                .Where(report => projectIds.Contains(report.ProjectId))
                .ToListAsync(cancellationToken));
        await _context.RemoveReviewsAsync(
            _context.MarketReviews
                .Where(review => review.SubjectType == (int)ReviewSubjectType.Agency && review.SubjectId == agencyId),
            cancellationToken);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            _context.ChangeTracker.Clear();
            return false;
        }
    }
}
