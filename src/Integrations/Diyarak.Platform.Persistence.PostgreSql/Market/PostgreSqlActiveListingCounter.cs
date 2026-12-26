using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlActiveListingCounter : IActiveListingCounter
{
    // A listing waiting for review counts, so approving it never takes a publisher over quota (ADR-0108).
    private static readonly int[] ActiveStatuses = [(int)ListingStatus.Published, (int)ListingStatus.Paused, (int)ListingStatus.PendingReview];

    private readonly PlatformDbContext _context;

    public PostgreSqlActiveListingCounter(PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public Task<int> CountActiveByPublisherAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
        _context.MarketListings.AsNoTracking()
            .CountAsync(
                listing => listing.PublisherUserId == publisherUserId && ActiveStatuses.Contains(listing.Status),
                cancellationToken);

    public async Task<int> HoldAndCountActiveAsync(Guid publisherUserId, CancellationToken cancellationToken = default)
    {
        await AdvisoryLock.HoldPublisherAsync(_context, publisherUserId, cancellationToken);
        return await CountActiveByPublisherAsync(publisherUserId, cancellationToken);
    }
}
