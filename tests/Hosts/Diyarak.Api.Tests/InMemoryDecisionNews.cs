using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Tests;

internal sealed class InMemoryDecisionNews : IDecisionNewsQuery
{
    public Dictionary<Guid, IReadOnlyList<DecisionNewsItem>> ByOwner { get; } = [];

    public Task<IReadOnlyList<DecisionNewsItem>> ListAsync(
        Guid ownerUserId, IReadOnlyCollection<ModerationLogAction> actions, DateTimeOffset since, int take, CancellationToken cancellationToken = default) =>
        Task.FromResult(ByOwner.GetValueOrDefault(ownerUserId) ?? []);
}
