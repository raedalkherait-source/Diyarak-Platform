using System.Collections.Concurrent;
using Diyarak.Market.Application.Photos;

namespace Diyarak.Api.Tests;

internal sealed class InMemoryPhotoFileDeletions : IPhotoFileDeletionStore
{
    public ConcurrentDictionary<string, DateTimeOffset> Queued { get; } = new(StringComparer.Ordinal);

    public bool Fail { get; init; }

    public int Lists { get; private set; }

    public Task AddAsync(string storageKey, DateTimeOffset queuedAt, CancellationToken cancellationToken = default)
    {
        Queued[storageKey] = queuedAt;
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListAsync(DateTimeOffset queuedBefore, string? afterKey, int take, CancellationToken cancellationToken = default)
    {
        Lists++;
        return Fail
            ? throw new InvalidOperationException("database unavailable")
            : Task.FromResult<IReadOnlyList<string>>([.. Queued.Where(item => item.Value < queuedBefore).Select(item => item.Key).Order(StringComparer.Ordinal).Take(take)]);
    }

    public Task RemoveAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        Queued.TryRemove(storageKey, out _);
        return Task.CompletedTask;
    }
}
