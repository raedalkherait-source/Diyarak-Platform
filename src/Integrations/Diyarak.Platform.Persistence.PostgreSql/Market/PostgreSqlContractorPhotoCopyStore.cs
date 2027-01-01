using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlContractorPhotoCopyStore(PlatformDbContext db) : IContractorPhotoCopyStore
{
    public async Task<IReadOnlyList<ContractorPhotoCopy>> ListCopiesAsync(IReadOnlyCollection<Guid> contractorIds, CancellationToken cancellationToken = default)
    {
        if (contractorIds.Count == 0)
            return [];

        Guid[] ids = [.. contractorIds];
        return await db.Database.SqlQuery<ContractorPhotoCopy>(
            $"""
            WITH matches AS (
                SELECT mine.contractor_id, other.contractor_id AS other_id, count(DISTINCT mine.id)::int AS photos
                FROM market.contractor_photos AS mine
                JOIN market.contractor_photos AS other
                    ON other.contractor_id <> mine.contractor_id AND other.fingerprint IS NOT NULL
                    AND bit_count((mine.fingerprint # other.fingerprint)::bit(64)) <= {IPhotoCopyStore.MaximumDifference}
                WHERE mine.contractor_id = ANY ({ids}) AND mine.fingerprint IS NOT NULL
                GROUP BY mine.contractor_id, other.contractor_id
            )
            SELECT matches.contractor_id AS "ContractorId", other.id AS "OtherId", other.name AS "Name",
                other.is_published AS "IsPublished", matches.photos AS "Photos"
            FROM matches JOIN market.contractors AS other ON other.id = matches.other_id
            WHERE other.was_published OR other.review_requested_at IS NOT NULL
            ORDER BY matches.contractor_id, matches.photos DESC, other.created_at, other.id
            """).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<StoppedContractorPhoto>> ListStoppedAsync(IReadOnlyCollection<Guid> contractorIds, CancellationToken cancellationToken = default)
    {
        if (contractorIds.Count == 0)
            return [];

        Guid[] ids = [.. contractorIds];
        return await db.Database.SqlQuery<StoppedContractorPhoto>(
            $"""
            SELECT DISTINCT photo.contractor_id AS "ContractorId", stop.user_id AS "StoppedUserId",
                (SELECT email FROM identity.email_accounts WHERE user_id = stop.user_id ORDER BY created_at LIMIT 1) AS "StoppedEmail"
            FROM market.contractor_photos AS photo
            JOIN market.contractors AS contractor ON contractor.id = photo.contractor_id
            CROSS JOIN (SELECT user_id, unnest(photo_fingerprints) AS fingerprint FROM market.publishing_stops) AS stop
            WHERE photo.contractor_id = ANY ({ids}) AND stop.user_id <> contractor.owner_user_id
                AND bit_count((photo.fingerprint # stop.fingerprint)::bit(64)) <= {IPhotoCopyStore.MaximumDifference}
            ORDER BY photo.contractor_id, stop.user_id
            """).ToListAsync(cancellationToken);
    }

    public Task<bool> WasStoppedAsync(long fingerprint, Guid ownerUserId, CancellationToken cancellationToken = default) =>
        db.Database.SqlQuery<bool>(
            $"""
            SELECT EXISTS (
                SELECT FROM market.publishing_stops AS stop, unnest(stop.photo_fingerprints) AS had (fingerprint)
                WHERE stop.user_id <> {ownerUserId}
                    AND bit_count(({fingerprint} # had.fingerprint)::bit(64)) <= {IPhotoCopyStore.MaximumDifference}) AS "Value"
            """).SingleAsync(cancellationToken);
}
