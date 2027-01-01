using Diyarak.Market.Application.Moderation;

namespace Diyarak.Market.Application.Tests;

internal sealed class InMemoryPublishingStops : IPublishingStopStore
{
    public Dictionary<Guid, PublishingStop> Stops { get; } = [];

    public Task<PublishingStop?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stops.GetValueOrDefault(userId));

    public Task<IReadOnlyList<PublishingStopItem>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PublishingStopItem>>([.. Stops.Values.Select(stop => new PublishingStopItem(stop, null))]);

    public Task<bool> TryAddAsync(PublishingStop stop, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stops.TryAdd(stop.UserId, stop));

    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Stops.Remove(userId));

    public Task<PublisherAccount?> FindAccountAsync(Guid userId, int listings, CancellationToken cancellationToken = default) =>
        Task.FromResult<PublisherAccount?>(null);

    public Task<IReadOnlyList<PublisherListing>> ListOpenListingsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PublisherListing>>([]);
}
