using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlListingChangeStore(PlatformDbContext context) : IListingChangeStore
{
    // One statement each, so that changes at the same moment are all kept.
    public Task RecordAsync(Guid listingId, ListingChange what, string? previousHeadline, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO market.listing_changes AS c (listing_id, what, previous_headline, first_at, last_at)
            VALUES ({listingId}, {(int)what}, {previousHeadline}, {at}, {at})
            ON CONFLICT (listing_id) DO UPDATE
            SET what = c.what | EXCLUDED.what,
                previous_headline = COALESCE(c.previous_headline, EXCLUDED.previous_headline),
                last_at = GREATEST(c.last_at, EXCLUDED.last_at)
            """,
            cancellationToken);

    public Task RecordPropertyAsync(Guid propertyId, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        context.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO market.listing_changes AS c (listing_id, what, first_at, last_at)
            SELECT id, {(int)ListingChange.Property}, {at}, {at}
            FROM market.listings
            WHERE subject_id = {propertyId} AND status IN ({(int)ListingStatus.Published}, {(int)ListingStatus.Paused})
            ON CONFLICT (listing_id) DO UPDATE
            SET what = c.what | EXCLUDED.what,
                last_at = GREATEST(c.last_at, EXCLUDED.last_at)
            """,
            cancellationToken);

    public async Task<ListingChanges?> FindAsync(Guid listingId, CancellationToken cancellationToken = default) =>
        await context.MarketListingChanges.AsNoTracking().SingleOrDefaultAsync(change => change.ListingId == listingId, cancellationToken) is { } record
            ? ToDomain(record)
            : null;

    public async Task<IReadOnlyList<ListingChanges>> ListPublishedAsync(int take, CancellationToken cancellationToken = default)
    {
        List<MarketListingChangeRecord> records = await context.MarketListingChanges
            .AsNoTracking()
            .Where(change => context.MarketListings.Any(listing => listing.Id == change.ListingId && listing.Status == (int)ListingStatus.Published))
            .OrderBy(change => change.FirstAt)
            .ThenBy(change => change.ListingId)
            .Take(take)
            .ToListAsync(cancellationToken);

        return [.. records.Select(ToDomain)];
    }

    public async Task<bool> ForgetAsync(Guid listingId, DateTimeOffset? lastAt, CancellationToken cancellationToken = default) =>
        await context.MarketListingChanges
            .Where(change => change.ListingId == listingId && (lastAt == null || change.LastAt <= lastAt))
            .ExecuteDeleteAsync(cancellationToken) > 0;

    private static ListingChanges ToDomain(MarketListingChangeRecord record) =>
        new(record.ListingId, (ListingChange)record.What, record.PreviousHeadline, record.FirstAt, record.LastAt);
}
