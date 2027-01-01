using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Tests;

internal sealed class InMemoryPublishingStops : IPublishingStopStore
{
    public Dictionary<Guid, PublisherAccount> Accounts { get; } = [];

    public Dictionary<Guid, PublishingStop> Stops { get; } = [];

    public Task<PublishingStop?> FindAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stops.GetValueOrDefault(userId));

    public Task<IReadOnlyList<PublishingStopItem>> ListAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PublishingStopItem>>([.. Stops.Values.Select(stop => new PublishingStopItem(stop, null))]);

    public Task<bool> TryAddAsync(PublishingStop stop, CancellationToken cancellationToken = default) =>
        Task.FromResult(Stops.TryAdd(stop.UserId, stop));

    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(Stops.Remove(userId));

    public Task<PublisherAccount?> FindAccountAsync(Guid userId, int listings, CancellationToken cancellationToken = default) =>
        Task.FromResult(Accounts.GetValueOrDefault(userId) is { } account ? account with { Stop = Stops.GetValueOrDefault(userId) } : null);

    public Task RecordStoppedListingsAsync(Guid userId, IReadOnlyCollection<StoppedListing> listings, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<IReadOnlyList<StoppedListing>> ListUnchangedAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<StoppedListing>>([]);

    public Task<IReadOnlyList<PublisherListing>> ListOpenListingsAsync(Guid userId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PublisherListing>>([.. Accounts[userId].Listings]);

    public HashSet<Guid> WithStoppedNumber { get; } = [];

    public Task<bool> UsesStoppedNumberAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(WithStoppedNumber.Contains(userId));

    public Task<IReadOnlyList<ReusedNumber>> ListReusedNumbersAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ReusedNumber>>([.. WithStoppedNumber.Select(userId => new ReusedNumber(userId, null, Stops.Keys.First(), null))]);

    public Task<bool> ClearNumberAsync(Guid userId, DateTimeOffset at, CancellationToken cancellationToken = default) =>
        Task.FromResult(WithStoppedNumber.Remove(userId));
}
