using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// Published listings by their last confirmation, oldest first, through
/// <c>ix_market_listings_status_confirmed_at</c> (ADR-0110). A listing with a promotion ending after
/// the cutoff is left out, through <c>ix_market_listing_promotions_listing_id_ends_at</c>; so is one
/// whose request to confirm it does not count yet, or no longer does.
/// </summary>
internal sealed class PostgreSqlStaleListingQuery(PlatformDbContext context) : IStaleListingQuery
{
    public async Task<IReadOnlyList<Guid>> ListDueForConfirmationRequestAsync(
        DateTimeOffset since,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);

        // Not asked yet, or asked before a promotion bought since, which moved the end of the period.
        return await Stale(since)
            .Where(listing => listing.ConfirmationRequestedAt == null || context.MarketListingPromotions.Any(
                promotion => promotion.ListingId == listing.Id && promotion.EndsAt > listing.ConfirmationRequestedAt))
            .OrderBy(listing => listing.ConfirmedAt)
            .ThenBy(listing => listing.Id)
            .Select(listing => listing.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Guid>> ListDueForExpiryAsync(
        DateTimeOffset since,
        DateTimeOffset askedBefore,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);

        return await Stale(since)
            .Where(listing => listing.ConfirmationRequestedAt < askedBefore)
            .Where(listing => !context.MarketListingPromotions.Any(
                promotion => promotion.ListingId == listing.Id && promotion.EndsAt > listing.ConfirmationRequestedAt))
            .OrderBy(listing => listing.ConfirmedAt)
            .ThenBy(listing => listing.Id)
            .Select(listing => listing.Id)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    /// <summary>Published listings neither confirmed nor featured since <paramref name="since"/>.</summary>
    private IQueryable<MarketListingRecord> Stale(DateTimeOffset since) =>
        context.MarketListings.AsNoTracking()
            .Where(listing => listing.Status == (int)ListingStatus.Published && listing.ConfirmedAt < since)
            .Where(listing => !context.MarketListingPromotions.Any(
                promotion => promotion.ListingId == listing.Id && promotion.EndsAt > since));

    public Task<bool> WasFeaturedSinceAsync(
        Guid listingId,
        DateTimeOffset since,
        CancellationToken cancellationToken = default) =>
        context.MarketListingPromotions.AsNoTracking()
            .AnyAsync(promotion => promotion.ListingId == listingId && promotion.EndsAt > since, cancellationToken);

    public async Task<IReadOnlyDictionary<Guid, DateTimeOffset>> FindFeaturedUntilAsync(
        IReadOnlyCollection<Guid> listingIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listingIds);
        if (listingIds.Count == 0)
            return new Dictionary<Guid, DateTimeOffset>();

        Guid[] ids = [.. listingIds];
        return await context.MarketListingPromotions.AsNoTracking()
            .Where(promotion => ids.Contains(promotion.ListingId))
            .GroupBy(promotion => promotion.ListingId)
            .Select(group => new { ListingId = group.Key, Until = group.Max(promotion => promotion.EndsAt) })
            .ToDictionaryAsync(item => item.ListingId, item => item.Until, cancellationToken);
    }
}
