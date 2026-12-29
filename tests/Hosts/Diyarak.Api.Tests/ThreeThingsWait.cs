using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Tests;

internal sealed class ThreeThingsWait : IWaitingWorkQuery
{
    public Task<int> CountAsync(CancellationToken cancellationToken = default) => Task.FromResult(3);
}
