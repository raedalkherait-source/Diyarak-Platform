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
        _context.MarketAgencyPackages.RemoveRange(
            await _context.MarketAgencyPackages
                .Where(package => package.AgencyId == agencyId)
                .ToListAsync(cancellationToken));
        _context.MarketOffPlanProjects.RemoveRange(
            await _context.MarketOffPlanProjects
                .Where(project => project.AgencyId == agencyId)
                .ToListAsync(cancellationToken));
        _context.MarketReviews.RemoveRange(
            await _context.MarketReviews
                .Where(review => review.SubjectType == (int)ReviewSubjectType.Agency && review.SubjectId == agencyId)
                .ToListAsync(cancellationToken));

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
