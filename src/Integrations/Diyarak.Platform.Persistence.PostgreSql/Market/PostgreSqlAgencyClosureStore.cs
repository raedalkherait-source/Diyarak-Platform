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

        await StageAsync(_context, agency, cancellationToken);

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

    /// <summary>Marks the agency and all that exists only through it for deletion; the caller saves.</summary>
    /// <returns>The files of its projects' photos. They are queued, so what the caller leaves is deleted within the hours after.</returns>
    internal static async Task<IReadOnlyList<string>> StageAsync(PlatformDbContext context, MarketAgencyRecord agency, CancellationToken cancellationToken)
    {
        context.MarketAgencies.Remove(agency);
        List<MarketAgencyPackageRecord> packages = await context.MarketAgencyPackages
            .Where(package => package.AgencyId == agency.Id)
            .ToListAsync(cancellationToken);
        context.MarketAgencyPackages.RemoveRange(packages);

        List<MarketOffPlanProjectRecord> projects = await context.MarketOffPlanProjects
            .Where(project => project.AgencyId == agency.Id)
            .ToListAsync(cancellationToken);
        context.MarketOffPlanProjects.RemoveRange(projects);
        List<Guid> projectIds = [.. projects.Select(project => project.Id)];
        List<MarketProjectPhotoRecord> photos = await context.MarketProjectPhotos
            .Where(photo => projectIds.Contains(photo.ListingId))
            .ToListAsync(cancellationToken);
        List<string> photoFiles = [.. photos.Select(photo => photo.StorageKey)];
        context.MarketProjectPhotos.RemoveRange(photos);
        context.QueuePhotoFileDeletions(photoFiles);

        // Notices about the agency, its packages and its projects (ADR-0096, ADR-0192): nothing is left to tell, and they
        // point at rows that are going.
        List<Guid> subjectIds = [agency.Id, .. packages.Select(package => package.Id), .. projectIds];
        context.MarketOwnerNotices.RemoveRange(
            await context.MarketOwnerNotices
                .Where(notice => subjectIds.Contains(notice.SubjectId))
                .ToListAsync(cancellationToken));
        context.MarketListingDailyStatistics.RemoveRange(
            await context.MarketListingDailyStatistics
                .Where(statistics => projectIds.Contains(statistics.ListingId))
                .ToListAsync(cancellationToken));
        context.MarketProjectReports.RemoveRange(
            await context.MarketProjectReports
                .Where(report => projectIds.Contains(report.ProjectId))
                .ToListAsync(cancellationToken));
        await context.RemoveReviewsAsync(
            context.MarketReviews
                .Where(review => review.SubjectType == (int)ReviewSubjectType.Agency && review.SubjectId == agency.Id),
            cancellationToken);
        context.MarketAgencyReports.RemoveRange(
            await context.MarketAgencyReports
                .Where(report => report.AgencyId == agency.Id)
                .ToListAsync(cancellationToken));
        return photoFiles;
    }
}
