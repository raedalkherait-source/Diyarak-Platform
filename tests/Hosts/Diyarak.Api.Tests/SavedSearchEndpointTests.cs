using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Api.SavedSearchAlerts;
using Diyarak.Market.Application;
using Diyarak.Market.Application.SavedSearches;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SavedSearchEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task Unauthenticated_request_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/saved-searches")).StatusCode);
    }

    [Fact]
    public async Task Create_saved_search_returns_201()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/market/saved-searches",
            new { Name = "Damascus apartments", Query = "city=Damascus&transactionIntent=Sell" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Damascus apartments", body.RootElement.GetProperty("name").GetString());
        Assert.NotEqual(Guid.Empty, body.RootElement.GetProperty("searchId").GetGuid());
    }

    [Fact]
    public async Task Create_duplicate_search_returns_409()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);
        string query = "city=Damascus&transactionIntent=Sell";

        await client.PostAsJsonAsync("/api/market/saved-searches", new { Name = "Search 1", Query = query });
        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/market/saved-searches",
            new { Name = "Search 2", Query = query });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_with_null_body_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync<object?>("/api/market/saved-searches", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_returns_empty_items()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        string json = await client.GetStringAsync("/api/market/saved-searches");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task List_returns_created_search()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        await client.PostAsJsonAsync("/api/market/saved-searches", new { Name = "My search", Query = "city=Aleppo" });

        string json = await client.GetStringAsync("/api/market/saved-searches");
        using JsonDocument body = JsonDocument.Parse(json);
        JsonElement items = body.RootElement.GetProperty("items");

        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal("My search", items[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task List_has_no_store_cache_control()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/saved-searches");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Mark_seen_returns_204()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/market/saved-searches",
            new { Name = "To mark seen", Query = "city=Homs" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Guid searchId = created.RootElement.GetProperty("searchId").GetGuid();

        HttpResponseMessage response = await client.PostAsync($"/api/market/saved-searches/{searchId}/seen", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Mark_seen_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsync($"/api/market/saved-searches/{Guid.NewGuid()}/seen", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_search_returns_204()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/market/saved-searches",
            new { Name = "To delete", Query = "city=Latakia" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Guid searchId = created.RootElement.GetProperty("searchId").GetGuid();

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/saved-searches/{searchId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/saved-searches/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>Nobody is told that messages will come where the server sends none (ADR-0253).</summary>
    [Theory]
    [InlineData(true, HttpStatusCode.NoContent)]
    [InlineData(false, HttpStatusCode.Conflict)]
    public async Task Alerts_can_be_turned_on_only_where_the_server_sends_them(bool sent, HttpStatusCode expected)
    {
        using var factory = new TestApiFactory();
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton(new SavedSearchAlertOptions { Enabled = sent }))));
        using HttpClient client = configured.CreateClient();
        client.DefaultRequestHeaders.Authorization = factory.ClientFor(UserId).DefaultRequestHeaders.Authorization;

        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/market/saved-searches",
            new { Name = "Alert me", Query = "city=Tartus" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Assert.Equal(sent, created.RootElement.GetProperty("alertsAvailable").GetBoolean());
        string alerts = $"/api/market/saved-searches/{created.RootElement.GetProperty("searchId").GetGuid()}/alerts";

        HttpResponseMessage on = await client.PutAsJsonAsync(alerts, new { Enabled = true });
        Assert.Equal(expected, on.StatusCode);
        Assert.Equal(!sent, (await on.Content.ReadAsStringAsync()).Contains("market.saved_search.alerts_unavailable", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(alerts, new { Enabled = false })).StatusCode);
    }

    [Fact]
    public async Task A_link_from_an_alert_stops_all_alerts_of_its_user_without_signing_in()
    {
        const string stop = "/api/market/public/saved-search-alerts/stop";
        using var factory = new TestApiFactory();
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton(new SavedSearchAlertOptions { Enabled = true }))));
        using HttpClient visitor = configured.CreateClient();
        var store = configured.Services.GetRequiredService<ISavedSearchStore>();
        var tokens = configured.Services.GetRequiredService<AlertStopTokens>();
        var other = Guid.NewGuid();
        foreach (Guid user in new[] { UserId, UserId, other })
            await store.TryAddAsync(new SavedSearch(Guid.NewGuid(), user, "x", $"q={Guid.NewGuid()}", default, default, AlertsEnabled: true));

        foreach (string? wrong in new[] { null, "", "x", tokens.For(Guid.Empty), new AlertStopTokens(new byte[32]).For(UserId) })
            Assert.Equal(HttpStatusCode.BadRequest, (await visitor.PostAsJsonAsync(stop, new { Token = wrong })).StatusCode);
        Assert.All(await store.ListAsync(UserId), search => Assert.True(search.AlertsEnabled));

        // Twice, because mailboxes repeat a request.
        for (int time = 0; time < 2; time++)
            Assert.Equal(HttpStatusCode.NoContent, (await visitor.PostAsJsonAsync(stop, new { Token = tokens.For(UserId) })).StatusCode);
        Assert.All(await store.ListAsync(UserId), search => Assert.False(search.AlertsEnabled));
        Assert.True(Assert.Single(await store.ListAsync(other)).AlertsEnabled);
    }

    [Fact]
    public async Task Invalid_search_id_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync("/api/market/saved-searches/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Another_user_cannot_mark_toggle_or_delete_a_saved_search()
    {
        using var factory = new TestApiFactory();
        using HttpClient owner = factory.ClientFor(UserId);
        using HttpClient stranger = factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage createResponse = await owner.PostAsJsonAsync(
            "/api/market/saved-searches",
            new { Name = "Private search", Query = "city=Latakia" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Guid searchId = created.RootElement.GetProperty("searchId").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PostAsync($"/api/market/saved-searches/{searchId}/seen", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"/api/market/saved-searches/{searchId}/alerts", new { Enabled = false })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/market/saved-searches/{searchId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/api/market/saved-searches/{searchId}")).StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<ISavedSearchStore>();
            services.AddSingleton<ISavedSearchStore>(new InMemorySavedSearchStore());
            services.RemoveAll<IPublishedListingQuery>();
            services.AddSingleton<IPublishedListingQuery>(new EmptyListingQuery());
        }
    }

    private sealed class InMemorySavedSearchStore : ISavedSearchStore
    {
        private readonly List<SavedSearch> _searches = [];

        public Task<bool> TryAddAsync(SavedSearch search, CancellationToken cancellationToken = default)
        {
            _searches.Add(search);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<SavedSearch>> ListAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SavedSearch>>([.. _searches.Where(s => s.UserId == userId).OrderByDescending(s => s.CreatedAt)]);

        public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_searches.Count(s => s.UserId == userId));

        public Task<bool> ExistsWithQueryAsync(Guid userId, string query, CancellationToken cancellationToken = default) =>
            Task.FromResult(_searches.Any(s => s.UserId == userId && s.Query == query));

        public Task<bool> MarkSeenAsync(Guid userId, Guid searchId, DateTimeOffset seenAt, CancellationToken cancellationToken = default)
        {
            int index = _searches.FindIndex(s => s.UserId == userId && s.Id == searchId);
            if (index < 0) return Task.FromResult(false);
            _searches[index] = _searches[index] with { LastSeenAt = seenAt };
            return Task.FromResult(true);
        }

        public Task<bool> DeleteAsync(Guid userId, Guid searchId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_searches.RemoveAll(s => s.UserId == userId && s.Id == searchId) > 0);

        public Task<bool> SetAlertsAsync(Guid userId, Guid searchId, bool enabled, CancellationToken cancellationToken = default)
        {
            int index = _searches.FindIndex(s => s.UserId == userId && s.Id == searchId);
            if (index < 0) return Task.FromResult(false);
            _searches[index] = _searches[index] with { AlertsEnabled = enabled };
            return Task.FromResult(true);
        }

        public Task StopAlertsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            for (int index = 0; index < _searches.Count; index++)
            {
                if (_searches[index].UserId == userId)
                    _searches[index] = _searches[index] with { AlertsEnabled = false };
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Guid>> ListUsersDueForAlertsAsync(DateTimeOffset alertedBefore, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task MarkAlertedAsync(Guid userId, DateTimeOffset alertedAt, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ReturnAlertAsync(IReadOnlyList<SavedSearch> before, DateTimeOffset alertedAt, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task MarkAlertCheckedAsync(Guid userId, DateTimeOffset checkedAt, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class EmptyListingQuery : IPublishedListingQuery
    {
        public Task<IReadOnlyList<PublishedListingProjection>> ListPageAsync(int skip, int take, PublishedListingSearchCriteria? criteria = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublishedListingProjection>>([]);
    }
}
