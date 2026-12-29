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

    /// <summary>Who has a featured period, and when it ends.</summary>
    public (Guid Publisher, FeaturedPeriodEnd End)? Ending { get; set; }

    public Task<IReadOnlyList<FeaturedPeriodEnd>> ListEndsAsync(Guid publisherUserId, DateTimeOffset from, DateTimeOffset to, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<FeaturedPeriodEnd>>(
            Ending is { } ending && ending.Publisher == publisherUserId && ending.End.EndsAt > from && ending.End.EndsAt <= to ? [ending.End] : []);
}
