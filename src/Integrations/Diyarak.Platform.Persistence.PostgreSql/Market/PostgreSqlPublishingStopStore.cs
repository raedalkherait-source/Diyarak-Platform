using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlPublishingStopStore(PlatformDbContext db) : IPublishingStopStore
{
    private static readonly int[] OpenStatuses = [(int)ListingStatus.Published, (int)ListingStatus.Paused, (int)ListingStatus.PendingReview];

    public async Task<PublishingStop?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.MarketPublishingStops.AsNoTracking()
            .SingleOrDefaultAsync(stop => stop.UserId == userId, cancellationToken) is { } record
                ? ToStop(record)
                : null;

    public Task<IReadOnlyList<PublishingStopItem>> ListAsync(CancellationToken cancellationToken = default) =>
        ReadAsync(db.MarketPublishingStops.AsNoTracking(), cancellationToken);

    private async Task<IReadOnlyList<PublishingStopItem>> ReadAsync(IQueryable<MarketPublishingStopRecord> stops, CancellationToken cancellationToken)
    {
        var rows = await stops
            .OrderByDescending(stop => stop.StoppedAt)
            .ThenBy(stop => stop.UserId)
            .Select(stop => new
            {
                Record = stop,
                Email = db.EmailAccounts
                    .Where(account => account.UserId == stop.UserId)
                    .OrderBy(account => account.CreatedAt)
                    .Select(account => account.Email)
                    .FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new PublishingStopItem(ToStop(row.Record), row.Email))];
    }

    public async Task<bool> TryAddAsync(PublishingStop stop, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stop);

        await AdvisoryLock.HoldPublisherAsync(db, stop.UserId, cancellationToken);
        return await db.TryInsertAsync(
            new MarketPublishingStopRecord
            {
                UserId = stop.UserId,
                StoppedAt = stop.StoppedAt,
                Reason = stop.Reason,
                // Kept, since its owner can change the number afterwards (ADR-0311).
                NumberKeys = [.. await db.Database.SqlQuery<string>(
                    $"""
                    SELECT market.number_key(phone_number) AS "Value" FROM market.contact_phones WHERE user_id = {stop.UserId}
                    UNION SELECT market.number_key(phone) FROM market.contractors WHERE owner_user_id = {stop.UserId}
                    """).Where(key => key != null).ToListAsync(cancellationToken)],
                // Likewise: the photos can be deleted afterwards (ADR-0313, ADR-0327, ADR-0328).
                PhotoFingerprints = [.. await db.MarketListingPhotos
                    .Where(photo => photo.Fingerprint != null && db.MarketListings.Any(listing => listing.Id == photo.ListingId && listing.PublisherUserId == stop.UserId))
                    .Select(photo => photo.Fingerprint!.Value)
                    .Union(db.MarketContractorPhotos
                        .Where(photo => photo.Fingerprint != null && db.MarketContractors.Any(contractor => contractor.Id == photo.ListingId && contractor.OwnerUserId == stop.UserId))
                        .Select(photo => photo.Fingerprint!.Value))
                    .Union(db.MarketProjectPhotos
                        .Where(photo => photo.Fingerprint != null && db.MarketOffPlanProjects.Any(project => project.Id == photo.ListingId &&
                            db.MarketAgencies.Any(agency => agency.Id == project.AgencyId && agency.OwnerUserId == stop.UserId)))
                        .Select(photo => photo.Fingerprint!.Value))
                    .ToListAsync(cancellationToken)],
            },
            cancellationToken);
    }

    public async Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.MarketPublishingStops.Where(stop => stop.UserId == userId).ExecuteDeleteAsync(cancellationToken) == 1;

    public async Task<PublisherAccount?> FindAccountAsync(Guid userId, int listings, CancellationToken cancellationToken = default)
    {
        var account = await db.EmailAccounts.AsNoTracking()
            .Where(candidate => candidate.UserId == userId)
            .OrderBy(candidate => candidate.CreatedAt)
            .Select(candidate => new { candidate.Email, candidate.CreatedAt })
            .FirstOrDefaultAsync(cancellationToken);
        if (account is null)
            return null;

        IQueryable<MarketListingRecord> owned = db.MarketListings.AsNoTracking().Where(listing => listing.PublisherUserId == userId);
        Dictionary<ListingStatus, int> counts = await owned
            .GroupBy(listing => listing.Status)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => (ListingStatus)group.Status, group => group.Count, cancellationToken);

        MarketAgencyRecord? agency = await db.MarketAgencies.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.OwnerUserId == userId, cancellationToken);
        MarketContractorRecord? contractor = await db.MarketContractors.AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.OwnerUserId == userId, cancellationToken);

        return new PublisherAccount(
            userId,
            EmailAddress.Create(account.Email),
            account.CreatedAt,
            counts,
            await ReadAsync(owned.OrderByDescending(listing => listing.CreatedAt).ThenBy(listing => listing.Id).Take(listings), cancellationToken),
            agency is null ? null : new PublisherPage(
                agency.Id,
                agency.Name,
                agency.SuspensionReason is null && agency.ReviewRequestedAt is null,
                agency.SuspensionReason is null && agency.ReviewRequestedAt is not null,
                agency.SuspensionReason is not null),
            contractor is null ? null : new PublisherPage(
                contractor.Id,
                contractor.Name,
                contractor.IsPublished,
                contractor.SuspensionReason is null && contractor.ReviewRequestedAt is not null,
                contractor.SuspensionReason is not null),
            await FindAsync(userId, cancellationToken),
            (await ListUnchangedAsync(userId, cancellationToken)).Count,
            await db.MarketReviews.CountAsync(review => review.AuthorUserId == userId, cancellationToken),
            await PostgreSqlReviewModerationQuery.ReadAsync(db, db.MarketReviews.Where(review => review.AuthorUserId == userId), 0, PublisherAccount.ReviewsShown, cancellationToken),
            await ReadAsync(
                db.MarketPublishingStops.AsNoTracking()
                    .Where(stop => db.MarketReusedNumbers.Any(reused => reused.UserId == userId && reused.StoppedUserId == stop.UserId)),
                cancellationToken));
    }

    public Task<bool> UsesStoppedNumberAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.MarketReusedNumbers.AnyAsync(reused => reused.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<ReusedNumber>> ListReusedNumbersAsync(CancellationToken cancellationToken = default)
    {
        var rows = await ReusedNumbersToDecide(db)
            .Select(reused => new { reused.UserId, reused.StoppedUserId })
            .Distinct()
            .OrderBy(reused => reused.UserId)
            .ThenBy(reused => reused.StoppedUserId)
            .Select(reused => new
            {
                reused.UserId,
                Email = db.EmailAccounts.Where(account => account.UserId == reused.UserId).OrderBy(account => account.CreatedAt).Select(account => account.Email).FirstOrDefault(),
                reused.StoppedUserId,
                StoppedEmail = db.EmailAccounts.Where(account => account.UserId == reused.StoppedUserId).OrderBy(account => account.CreatedAt).Select(account => account.Email).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new ReusedNumber(row.UserId, row.Email, row.StoppedUserId, row.StoppedEmail))];
    }

    public async Task<bool> ClearNumberAsync(Guid userId, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO market.cleared_numbers (user_id, number_key, cleared_at)
            SELECT DISTINCT user_id, number_key, {at} FROM market.reused_numbers WHERE user_id = {userId}
            ON CONFLICT DO NOTHING
            """,
            cancellationToken) > 0;

    /// <summary>Also counted as waiting work. An account that shows nothing needs no decision yet.</summary>
    internal static IQueryable<MarketReusedNumberRecord> ReusedNumbersToDecide(PlatformDbContext db) =>
        db.MarketReusedNumbers.Where(reused =>
            db.MarketListings.Any(listing => listing.PublisherUserId == reused.UserId && OpenStatuses.Contains(listing.Status)) ||
            db.MarketAgencies.Any(agency => agency.OwnerUserId == reused.UserId && agency.SuspensionReason == null) ||
            db.MarketContractors.Any(contractor => contractor.OwnerUserId == reused.UserId &&
                (contractor.IsPublished || (contractor.SuspensionReason == null && contractor.ReviewRequestedAt != null))));

    public async Task RecordStoppedListingsAsync(Guid userId, IReadOnlyCollection<StoppedListing> listings, CancellationToken cancellationToken = default)
    {
        Guid[] ids = [.. listings.Select(listing => listing.Id)];
        bool[] paused = [.. listings.Select(listing => listing.WasPaused)];
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO market.stopped_listings (listing_id, user_id, was_paused, content)
            SELECT listing.id, {userId}, listing.paused, market.listing_content(listing.id)
            FROM unnest({ids}, {paused}) AS listing (id, paused)
            """,
            cancellationToken);
    }

    public async Task<IReadOnlyList<StoppedListing>> ListUnchangedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        await db.Database.SqlQuery<StoppedListing>(
            $"""
            SELECT stopped.listing_id AS "Id", stopped.was_paused AS "WasPaused"
            FROM market.stopped_listings AS stopped
            JOIN market.publishing_stops AS stop ON stop.user_id = stopped.user_id
            WHERE stopped.user_id = {userId} AND stopped.content = market.listing_content(stopped.listing_id)
                -- A moderator who keeps it down may give the same reason again.
                AND NOT EXISTS (
                    SELECT FROM market.moderation_log AS entry
                    WHERE entry.subject_type = {(int)ModerationLogSubject.Listing} AND entry.subject_id = stopped.listing_id
                        AND entry.action = {(int)ModerationLogAction.ListingKeptSuspended} AND entry.occurred_at >= stop.stopped_at)
            ORDER BY stopped.listing_id
            """).ToListAsync(cancellationToken);

    public Task<IReadOnlyList<PublisherListing>> ListOpenListingsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        ReadAsync(
            db.MarketListings.AsNoTracking()
                .Where(listing => listing.PublisherUserId == userId && OpenStatuses.Contains(listing.Status))
                .OrderBy(listing => listing.Id),
            cancellationToken);

    private static async Task<IReadOnlyList<PublisherListing>> ReadAsync(IQueryable<MarketListingRecord> listings, CancellationToken cancellationToken)
    {
        var rows = await listings
            .Select(listing => new { listing.Id, listing.Headline, listing.Status })
            .ToListAsync(cancellationToken);
        return [.. rows.Select(row => new PublisherListing(row.Id, row.Headline, (ListingStatus)row.Status))];
    }

    private static PublishingStop ToStop(MarketPublishingStopRecord record) => new(record.UserId, record.StoppedAt, record.Reason);
}
