using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// A listing keeps its first publication time in every later status, so any listing with one shows
/// the publisher was published before (ADR-0108). Uses the publisher index.
/// </summary>
internal sealed class PostgreSqlPublicationHistory(PlatformDbContext context) : IPublicationHistory
{
    public Task<bool> HasPublishedAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
        context.MarketListings.AsNoTracking()
            .AnyAsync(listing => listing.PublisherUserId == publisherUserId && listing.FirstPublishedAt != null, cancellationToken);
}
