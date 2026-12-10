using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Tests;

public sealed class AgencyEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task Get_my_agency_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/agency")).StatusCode);
    }

    [Fact]
    public async Task Get_my_agency_returns_404_when_none()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/agency");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Save_agency_creates_new_and_returns_200()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsJsonAsync("/api/market/agency",
            new { Name = "Damascus Realty", City = "Damascus", Governorate = "Damascus", Description = "Test agency" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Damascus Realty", body.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Save_agency_with_null_body_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsJsonAsync<object?>("/api/market/agency", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_my_agency_returns_created_agency()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        await client.PutAsJsonAsync("/api/market/agency",
            new { Name = "Aleppo Homes", City = "Aleppo", Governorate = "Aleppo" });

        HttpResponseMessage response = await client.GetAsync("/api/market/agency");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Aleppo Homes", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Public_agency_page_returns_404_for_missing()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/agencies/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Public_agency_page_invalid_id_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/agencies/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Quota_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/quota")).StatusCode);
    }

    [Fact]
    public async Task Quota_returns_default_for_user_without_agency()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/quota");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.True(body.RootElement.GetProperty("quota").GetInt32() > 0);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Request_verification_without_agency_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/agency/verification",
            new { RegistrationNumber = "REG-123", Version = 1L });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryAgencyRepository _agencies = new();
        private readonly InMemoryListings _listings = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
                services.RemoveAll<IMarketListingRepository>();
                services.AddSingleton<IMarketListingRepository>(_listings);
                services.RemoveAll<IAgencyRepository>();
                services.AddSingleton<IAgencyRepository>(_agencies);
        }
    }

    private sealed class InMemoryListings : IMarketListingRepository
    {
        public Dictionary<Guid, MarketListing> Items { get; } = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([.. Items.Values.Where(l => l.PublisherUserId == publisherUserId)]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryAgencyRepository : IAgencyRepository
    {
        private readonly Dictionary<Guid, Agency> _byId = [];
        private readonly Dictionary<Guid, Agency> _byOwner = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_byId.GetValueOrDefault(agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_byOwner.GetValueOrDefault(ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                _byOwner.Where(kv => ownerUserIds.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                _byId.Where(kv => agencyIds.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([.. _byId.Values.Where(a => a.VerificationStatus == status).Take(take)]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default)
        {
            if (_byOwner.ContainsKey(agency.OwnerUserId))
                return Task.FromResult(false);
            _byId[agency.Id] = agency;
            _byOwner[agency.OwnerUserId] = agency;
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default)
        {
            _byId[agency.Id] = agency;
            _byOwner[agency.OwnerUserId] = agency;
            return Task.FromResult(true);
        }
    }
}
