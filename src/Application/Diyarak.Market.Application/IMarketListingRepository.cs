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

    public async Task<IReadOnlyList<MarketListing>> FindPageByPublisherUserIdAsync(
        Guid publisherUserId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IReadOnlyList<MarketListing> listings =
            await FindByPublisherUserIdAsync(
                publisherUserId,
                cancellationToken);

        return listings
            .OrderBy(listing => listing.Id)
            .Skip(skip)
            .Take(take)
            .ToArray();
    }

    public Task AddAsync(
        MarketListing listing,
        CancellationToken cancellationToken = default);

    public Task<bool> TrySaveAsync(
        MarketListing listing,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}
