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

    public async Task<IReadOnlyList<PublishingStopItem>> ListAsync(CancellationToken cancellationToken = default)
    {
        var rows = await db.MarketPublishingStops.AsNoTracking()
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
            new MarketPublishingStopRecord { UserId = stop.UserId, StoppedAt = stop.StoppedAt, Reason = stop.Reason },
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
            await FindAsync(userId, cancellationToken));
    }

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
