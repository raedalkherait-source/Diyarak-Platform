using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SavedSearchEndpointTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";
    private static readonly SymmetricSecurityKey SigningKey = new(Enumerable.Range(7, 32).Select(static v => (byte)v).ToArray());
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

    [Fact]
    public async Task Set_alerts_enabled_returns_204()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage createResponse = await client.PostAsJsonAsync(
            "/api/market/saved-searches",
            new { Name = "Alert me", Query = "city=Tartus" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Guid searchId = created.RootElement.GetProperty("searchId").GetGuid();

        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/market/saved-searches/{searchId}/alerts",
            new { Enabled = true });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_search_id_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync("/api/market/saved-searches/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        public HttpClient ClientFor(Guid userId)
        {
            HttpClient client = CreateClient();
            DateTime now = DateTime.UtcNow;
            string token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
            {
                Issuer = Issuer,
                Audience = Audience,
                IssuedAt = now,
                NotBefore = now,
                Expires = now.AddMinutes(5),
                TokenType = "at+jwt",
                Subject = new ClaimsIdentity([new Claim("sub", userId.ToString("D"))]),
                SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
            });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                    ["Authentication:Enabled"] = "true",
                    ["Authentication:Issuer"] = Issuer,
                    ["Authentication:Audience"] = Audience,
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalIdentityResolver>();
                services.AddSingleton<IExternalIdentityResolver>(new DirectResolver());
                services.RemoveAll<IMarketListingRepository>();
                services.AddSingleton<IMarketListingRepository>(new EmptyListingRepository());
                services.RemoveAll<IMarketPropertyRepository>();
                services.AddSingleton<IMarketPropertyRepository>(new AnyProperty());
                services.RemoveAll<IListingPhotoRepository>();
                services.AddSingleton<IListingPhotoRepository>(new EmptyListingPhotoRepository());
                services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyRepository>();
                services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyRepository>(new EmptyAgencyRepository());
                services.RemoveAll<IListingFavoriteStore>();
                services.AddSingleton<IListingFavoriteStore>(new NullFavoriteStore());
                services.RemoveAll<IMarketTransactionRunner>();
                services.AddSingleton<IMarketTransactionRunner>(new PassThroughTransactionRunner());
                services.RemoveAll<Diyarak.Market.Application.Statistics.IListingStatisticsStore>();
                services.AddSingleton<Diyarak.Market.Application.Statistics.IListingStatisticsStore>(new NullStatisticsStore());
                services.RemoveAll<ISavedSearchAlertNotifier>();
                services.AddSingleton<ISavedSearchAlertNotifier>(new NullAlertNotifier());
                services.RemoveAll<IOtpSender>();
                services.AddSingleton<IOtpSender>(new NullOtpSender());
                services.RemoveAll<IAccessTokenIssuer>();
                services.AddSingleton<IAccessTokenIssuer>(new NullAccessTokenIssuer());
                services.RemoveAll<IPublisherPhoneLookup>();
                services.AddSingleton<IPublisherPhoneLookup>(new NullPhoneLookup());
                services.RemoveAll<ISavedSearchStore>();
                services.AddSingleton<ISavedSearchStore>(new InMemorySavedSearchStore());
                services.RemoveAll<IPublishedListingQuery>();
                services.AddSingleton<IPublishedListingQuery>(new EmptyListingQuery());
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
                {
                    var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                    configuration.SigningKeys.Add(SigningKey);
                    options.Configuration = configuration;
                    options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                });
            });
        }
    }

    private sealed class InMemorySavedSearchStore : ISavedSearchStore
    {
        private readonly List<SavedSearch> _searches = [];

        public Task AddAsync(SavedSearch search, CancellationToken cancellationToken = default)
        {
            _searches.Add(search);
            return Task.CompletedTask;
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

        public Task<IReadOnlyList<Guid>> ListUsersDueForAlertsAsync(DateTimeOffset alertedBefore, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task MarkAlertedAsync(Guid userId, DateTimeOffset alertedAt, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class EmptyListingQuery : IPublishedListingQuery
    {
        public Task<IReadOnlyList<PublishedListingProjection>> ListPageAsync(int skip, int take, PublishedListingSearchCriteria? criteria = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublishedListingProjection>>([]);
    }
}
