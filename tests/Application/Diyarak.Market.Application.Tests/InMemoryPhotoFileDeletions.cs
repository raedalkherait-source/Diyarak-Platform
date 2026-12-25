using Diyarak.Market.Application.Photos;

namespace Diyarak.Market.Application.Tests;

internal sealed class InMemoryPhotoFileDeletions : IPhotoFileDeletionStore
{
    public SortedDictionary<string, DateTimeOffset> Queued { get; } = new(StringComparer.Ordinal);

    public Task AddAsync(string storageKey, DateTimeOffset queuedAt, CancellationToken cancellationToken = default)
    {
        Queued.Add(storageKey, queuedAt);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListAsync(DateTimeOffset queuedBefore, string? afterKey, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>(
            [.. Queued.Where(item => item.Value < queuedBefore && string.CompareOrdinal(item.Key, afterKey) > 0).Select(item => item.Key).Take(take)]);

    public Task RemoveAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        Queued.Remove(storageKey);
        return Task.CompletedTask;
    }
}
