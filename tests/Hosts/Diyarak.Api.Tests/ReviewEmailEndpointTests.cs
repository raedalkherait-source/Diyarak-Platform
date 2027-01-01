using System.Net;
using System.Net.Http.Json;
using Diyarak.Api.Market;
using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Market.Application.Reviews;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ReviewEmailEndpointTests
{
    private const string On = """{"enabled":true,"hasPage":false}""";
    private const string Off = """{"enabled":false,"hasPage":false}""";

    [Fact]
    public async Task Everybody_turns_only_their_own_emails_off_and_on()
    {
        using var factory = new Factory();
        using HttpClient one = factory.ClientFor(Guid.NewGuid()), other = factory.ClientFor(Guid.NewGuid());
        Assert.Equal(On, await one.GetStringAsync(ReviewEmailEndpoints.Path));

        Assert.Equal(HttpStatusCode.NoContent, (await one.PutAsJsonAsync(ReviewEmailEndpoints.Path, new { enabled = false })).StatusCode);
        Assert.Equal(Off, await one.GetStringAsync(ReviewEmailEndpoints.Path));
        Assert.Equal(On, await other.GetStringAsync(ReviewEmailEndpoints.Path));
        Assert.Equal(HttpStatusCode.BadRequest, (await one.PutAsJsonAsync(ReviewEmailEndpoints.Path, new { })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await one.PutAsJsonAsync(ReviewEmailEndpoints.Path, new { enabled = true })).StatusCode);
        Assert.Equal(On, await one.GetStringAsync(ReviewEmailEndpoints.Path));
    }

    [Fact]
    public async Task A_link_from_an_email_stops_them_without_signing_in_and_a_link_for_alerts_does_not()
    {
        using var factory = new Factory();
        using HttpClient visitor = factory.CreateClient();
        var user = Guid.NewGuid();
        var tokens = factory.Services.GetRequiredService<AlertStopTokens>();
        var store = factory.Services.GetRequiredService<IReviewEmailStore>();

        foreach (string? wrong in new[] { null, "x", tokens.For(Guid.Empty, StoppableEmail.Reviews), tokens.For(user) })
        {
            using HttpResponseMessage refused = await visitor.PostAsJsonAsync(ReviewEmailEndpoints.StopPath, new { Token = wrong });
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Contains("market.review_emails.invalid_stop_link", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        Assert.False(await store.AreStoppedAsync(user));
        Assert.Null(tokens.Read(tokens.For(user, StoppableEmail.Reviews)));

        // Twice, because mailboxes repeat a request.
        for (int time = 0; time < 2; time++)
            Assert.Equal(HttpStatusCode.NoContent, (await visitor.PostAsJsonAsync(ReviewEmailEndpoints.StopPath, new { Token = tokens.For(user, StoppableEmail.Reviews) })).StatusCode);
        Assert.True(await store.AreStoppedAsync(user));
    }

    [Fact]
    public async Task Nobody_reads_or_sets_it_without_an_account()
    {
        using var factory = new Factory();
        using HttpClient visitor = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync(ReviewEmailEndpoints.Path)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PutAsJsonAsync(ReviewEmailEndpoints.Path, new { enabled = false })).StatusCode);
    }

    private sealed class Factory : TestApiFactoryBase;
}

internal sealed class InMemoryReviewEmails : IReviewEmailStore
{
    private readonly HashSet<Guid> _stopped = [];

    public Task<bool> AreStoppedAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(_stopped.Contains(userId));

    public Task SetStoppedAsync(Guid userId, bool stopped, CancellationToken cancellationToken = default)
    {
        if (stopped)
            _stopped.Add(userId);
        else
            _stopped.Remove(userId);
        return Task.CompletedTask;
    }
}
