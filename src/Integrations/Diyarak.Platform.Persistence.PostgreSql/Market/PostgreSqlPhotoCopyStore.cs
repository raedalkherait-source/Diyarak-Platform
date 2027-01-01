using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlPhotoCopyStore(PlatformDbContext db) : IPhotoCopyStore
{
    public async Task<IReadOnlyList<PhotoCopy>> ListCopiesAsync(Guid listingId, int limit, CancellationToken cancellationToken = default)
    {
        List<CopyRow> rows = await db.Database.SqlQuery<CopyRow>(
            $"""
            WITH matches AS (
                SELECT other.listing_id, count(DISTINCT mine.id)::int AS photos
                FROM market.listing_photos AS mine
                JOIN market.listing_photos AS other
                    ON other.fingerprint IS NOT NULL AND bit_count((mine.fingerprint # other.fingerprint)::bit(64)) <= {IPhotoCopyStore.MaximumDifference}
                WHERE mine.listing_id = {listingId} AND mine.fingerprint IS NOT NULL
                GROUP BY other.listing_id
            )
            SELECT listing.id AS "ListingId", listing.headline AS "Headline", listing.status AS "Status", listing.publisher_user_id AS "PublisherUserId",
                EXISTS (SELECT FROM market.publishing_stops AS stop WHERE stop.user_id = listing.publisher_user_id) AS "PublisherStopped",
                matches.photos AS "Photos"
            FROM matches JOIN market.listings AS listing ON listing.id = matches.listing_id
            WHERE listing.status <> {(int)ListingStatus.Draft}
                AND listing.publisher_user_id <> (SELECT publisher_user_id FROM market.listings WHERE id = {listingId})
            ORDER BY matches.photos DESC, listing.created_at, listing.id
            LIMIT {limit}
            """).ToListAsync(cancellationToken);

        return [.. rows.Select(row => new PhotoCopy(row.ListingId, row.Headline, (ListingStatus)row.Status, row.PublisherUserId, row.PublisherStopped, row.Photos))];
    }

    public async Task<IReadOnlyList<StoppedPhotoUse>> ListStoppedAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default)
    {
        if (listingIds.Count == 0)
            return [];

        Guid[] ids = [.. listingIds];
        List<StoppedRow> rows = await db.Database.SqlQuery<StoppedRow>(
            $"""
            SELECT DISTINCT photo.listing_id AS "ListingId", stop.user_id AS "StoppedUserId",
                (SELECT email FROM identity.email_accounts WHERE user_id = stop.user_id ORDER BY created_at LIMIT 1) AS "StoppedEmail"
            FROM market.listing_photos AS photo
            JOIN market.listings AS listing ON listing.id = photo.listing_id
            CROSS JOIN (SELECT user_id, unnest(photo_fingerprints) AS fingerprint FROM market.publishing_stops) AS stop
            WHERE photo.listing_id = ANY ({ids}) AND stop.user_id <> listing.publisher_user_id
                AND bit_count((photo.fingerprint # stop.fingerprint)::bit(64)) <= {IPhotoCopyStore.MaximumDifference}
            ORDER BY photo.listing_id, stop.user_id
            """).ToListAsync(cancellationToken);

        return [.. rows.Select(row => new StoppedPhotoUse(row.ListingId, row.StoppedUserId, row.StoppedEmail))];
    }

    private sealed record CopyRow(Guid ListingId, string? Headline, int Status, Guid PublisherUserId, bool PublisherStopped, int Photos);

    private sealed record StoppedRow(Guid ListingId, Guid StoppedUserId, string? StoppedEmail);
}
