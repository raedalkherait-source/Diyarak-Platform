namespace Diyarak.Market.Application;

public interface IPublishedListingQuery
{
    public Task<IReadOnlyList<PublishedListingProjection>> ListPageAsync(
        int skip,
        int take,
        PublishedListingSearchCriteria? criteria = null,
        CancellationToken cancellationToken = default);

    /// <summary>Counts matching published listings, stopping at <paramref name="limit"/>.</summary>
    public async Task<int> CountAsync(
        PublishedListingSearchCriteria? criteria,
        int limit,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        IReadOnlyList<PublishedListingProjection> page =
            await ListPageAsync(0, limit, criteria, cancellationToken);

        return page.Count;
    }
}
