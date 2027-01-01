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

    public async Task<IReadOnlyList<OwnPhotoCopy>> ListOwnAsync(IReadOnlyCollection<Guid> listingIds, bool onlyTakenDown = false, CancellationToken cancellationToken = default)
    {
        if (listingIds.Count == 0)
            return [];

        Guid[] ids = [.. listingIds];
        // Which listings count is settled before any photos are compared: an agency has thousands of them.
        // A withdrawn listing no longer says that it was taken down; the log of the moderators does.
        List<OwnRow> rows = await db.Database.SqlQuery<OwnRow>(
            $"""
            WITH others AS MATERIALIZED (
                SELECT * FROM (
                    SELECT other.id, other.publisher_user_id, other.headline, other.status, other.transaction_intent, other.created_at,
                        other.status = {(int)ListingStatus.Suspended} OR (other.status = {(int)ListingStatus.Closed} AND COALESCE((
                            SELECT entry.action <> {(int)ModerationLogAction.ListingReinstated}
                            FROM market.moderation_log AS entry
                            WHERE entry.subject_type = {(int)ModerationLogSubject.Listing} AND entry.subject_id = other.id
                                AND entry.action IN ({(int)ModerationLogAction.ListingSuspended}, {(int)ModerationLogAction.ListingKeptSuspended}, {(int)ModerationLogAction.ListingReinstated})
                            ORDER BY entry.occurred_at DESC, entry.id DESC
                            LIMIT 1), FALSE)) AS taken_down
                    FROM market.listings AS other
                    WHERE other.publisher_user_id IN (SELECT publisher_user_id FROM market.listings WHERE id = ANY ({ids}))
                ) AS judged
                WHERE taken_down OR (NOT {onlyTakenDown} AND status IN ({(int)ListingStatus.Published}, {(int)ListingStatus.Paused}, {(int)ListingStatus.PendingReview}))
            )
            SELECT mine.id AS "ListingId", other.id AS "OtherId", other.headline AS "Headline", other.status AS "Status",
                other.taken_down AS "TakenDown", count(DISTINCT photo.id)::int AS "Photos"
            FROM market.listings AS mine
            JOIN others AS other ON other.publisher_user_id = mine.publisher_user_id AND other.id <> mine.id
                AND (other.taken_down OR other.transaction_intent = mine.transaction_intent)
            JOIN market.listing_photos AS photo ON photo.listing_id = mine.id AND photo.fingerprint IS NOT NULL
            JOIN market.listing_photos AS twin
                ON twin.listing_id = other.id AND twin.fingerprint IS NOT NULL
                AND bit_count((photo.fingerprint # twin.fingerprint)::bit(64)) <= {IPhotoCopyStore.MaximumDifference}
            WHERE mine.id = ANY ({ids})
            GROUP BY mine.id, other.id, other.headline, other.status, other.taken_down, other.created_at
            ORDER BY mine.id, other.taken_down DESC, "Photos" DESC, other.created_at, other.id
            """).ToListAsync(cancellationToken);

        return [.. rows.Select(row => new OwnPhotoCopy(row.ListingId, row.OtherId, row.Headline, (ListingStatus)row.Status, row.TakenDown, row.Photos))];
    }

    private sealed record CopyRow(Guid ListingId, string? Headline, int Status, Guid PublisherUserId, bool PublisherStopped, int Photos);

    private sealed record StoppedRow(Guid ListingId, Guid StoppedUserId, string? StoppedEmail);

    private sealed record OwnRow(Guid ListingId, Guid OtherId, string? Headline, int Status, bool TakenDown, int Photos);
}
