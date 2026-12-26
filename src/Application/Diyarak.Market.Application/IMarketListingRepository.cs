using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

public interface IMarketListingRepository
{
    public Task<MarketListing?> FindByIdAsync(
        Guid listingId,
        CancellationToken cancellationToken = default);

    /// <summary>Loads several listings at once; ids that do not exist are left out of the result.</summary>
    public async Task<IReadOnlyDictionary<Guid, MarketListing>> FindByIdsAsync(
        IReadOnlyCollection<Guid> listingIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listingIds);

        var found = new Dictionary<Guid, MarketListing>();
        foreach (Guid listingId in listingIds.Distinct())
        {
            if (await FindByIdAsync(listingId, cancellationToken) is { } listing)
                found[listingId] = listing;
        }

        return found;
    }

    public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(
        Guid publisherUserId,
        CancellationToken cancellationToken = default);

    /// <summary>Newest first, where the store knows when a listing was made (ADR-0129).</summary>
    public async Task<OwnedListingSlice> FindPageByPublisherUserIdAsync(
        Guid publisherUserId,
        OwnedListingFilter filter,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filter);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IReadOnlyList<MarketListing> listings =
            await FindByPublisherUserIdAsync(
                publisherUserId,
                cancellationToken);

        MarketListing[] found = [.. listings.Where(listing => filter.MatchesText(listing.Headline?.Value, placeWords: null))];
        MarketListing[] matching =
        [
            .. found
                .Where(listing => filter.MatchesStatus(listing.Status))
                .OrderBy(listing => listing.Id),
        ];

        return new OwnedListingSlice(
            [.. matching.Skip(skip).Take(take)],
            matching.Length,
            listings.CountBy(listing => listing.Status).ToDictionary(),
            found.CountBy(listing => listing.Status).ToDictionary());
    }

    public Task AddAsync(
        MarketListing listing,
        CancellationToken cancellationToken = default);

    /// <summary>Adds nothing and answers false when the id is already in use (ADR-0140).</summary>
    public async Task<bool> TryAddAsync(
        MarketListing listing,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(listing);

        if (await FindByIdAsync(listing.Id, cancellationToken) is not null)
            return false;

        await AddAsync(listing, cancellationToken);
        return true;
    }

    public Task<bool> TrySaveAsync(
        MarketListing listing,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}
