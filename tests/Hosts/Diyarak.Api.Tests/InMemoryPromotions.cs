using Diyarak.Market.Application.Payments;

namespace Diyarak.Api.Tests;

/// <summary>Remembers what was given back; every listing has lost <see cref="Passed"/>.</summary>
internal sealed class InMemoryPromotions : IListingPromotionStore
{
    public TimeSpan Passed { get; set; }

    public TimeSpan GivenBack { get; private set; }

    public Task<DateTimeOffset?> FindActiveUntilAsync(Guid listingId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
        Task.FromResult<DateTimeOffset?>(null);

    public Task AddAsync(Guid listingId, Guid orderId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task<TimeSpan> FindPassedAsync(Guid listingId, DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default) =>
        Task.FromResult(Passed);

    public Task GiveBackAsync(Guid listingId, TimeSpan time, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        GivenBack += time;
        return Task.CompletedTask;
    }
}
