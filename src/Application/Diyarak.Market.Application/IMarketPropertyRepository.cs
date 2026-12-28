using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application;

public interface IMarketPropertyRepository
{
    public Task<MarketProperty?> FindByIdAsync(
        Guid propertyId,
        CancellationToken cancellationToken = default);

    /// <summary>Those of the given ids that exist, in any order.</summary>
    public async Task<IReadOnlyList<MarketProperty>> FindByIdsAsync(
        IReadOnlyCollection<Guid> propertyIds,
        CancellationToken cancellationToken = default)
    {
        List<MarketProperty> properties = [];
        foreach (Guid propertyId in propertyIds)
        {
            if (await FindByIdAsync(propertyId, cancellationToken) is { } property)
                properties.Add(property);
        }

        return properties;
    }

    public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    public async Task<IReadOnlyList<MarketProperty>> FindPageByOwnerUserIdAsync(
        Guid ownerUserId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IReadOnlyList<MarketProperty> properties =
            await FindByOwnerUserIdAsync(
                ownerUserId,
                cancellationToken);

        return properties
            .OrderBy(property => property.Id)
            .Skip(skip)
            .Take(take)
            .ToArray();
    }

    public Task AddAsync(
        MarketProperty property,
        CancellationToken cancellationToken = default);

    /// <summary>Adds nothing and answers false when the id is already in use (ADR-0140).</summary>
    public async Task<bool> TryAddAsync(
        MarketProperty property,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(property);

        if (await FindByIdAsync(property.Id, cancellationToken) is not null)
            return false;

        await AddAsync(property, cancellationToken);
        return true;
    }

    public Task<bool> TrySaveAsync(
        MarketProperty property,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}
