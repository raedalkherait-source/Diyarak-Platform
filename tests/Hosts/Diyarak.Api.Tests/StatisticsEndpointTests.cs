using System.Net;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Tests;

public sealed class StatisticsEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public async Task Unauthenticated_view_beacon_returns_204()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsync($"/api/market/public/listings/{listing.Id}/views", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Authenticated_view_beacon_returns_204()
    {
        using var factory = new TestApiFactory();
        Guid publisherId = Guid.NewGuid();
        MarketListing listing = factory.AddPublishedListing(publisherId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsync($"/api/market/listings/{listing.Id}/views", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task View_beacon_with_invalid_id_returns_204()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsync("/api/market/public/listings/not-a-guid/views", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Get_statistics_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync($"/api/market/listings/{Guid.NewGuid()}/statistics")).StatusCode);
    }

    [Fact]
    public async Task Get_statistics_for_own_listing_returns_200()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync($"/api/market/listings/{listing.Id}/statistics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(listing.Id, body.RootElement.GetProperty("listingId").GetGuid());
        Assert.True(body.RootElement.GetProperty("days").GetArrayLength() >= 7);
    }

    [Fact]
    public async Task Get_statistics_for_non_owned_listing_returns_404()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(Guid.NewGuid());
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync($"/api/market/listings/{listing.Id}/statistics");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Get_statistics_has_no_store_cache_control()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync($"/api/market/listings/{listing.Id}/statistics");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Get_statistics_with_custom_days_returns_200()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync($"/api/market/listings/{listing.Id}/statistics?days=14");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(14, body.RootElement.GetProperty("days").GetArrayLength());
    }

    [Fact]
    public async Task List_statistics_returns_empty_for_no_listings()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/statistics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task List_statistics_returns_owned_listing_totals()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/statistics");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(30, body.RootElement.GetProperty("days").GetInt32());
    }

    [Fact]
    public async Task List_statistics_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/listings/statistics")).StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryListings _listings = new();

        public MarketListing AddPublishedListing(Guid publisherUserId)
        {
            var listing = new MarketListing(
                Guid.NewGuid(),
                publisherUserId,
                new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            listing.SetHeadline(new ListingHeadline("Test apartment"));
            listing.SetPrice(ListingPrice.OnRequest());
            listing.Publish();
            _listings.Items[listing.Id] = listing;
            return listing;
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
                services.RemoveAll<IMarketListingRepository>();
                services.AddSingleton<IMarketListingRepository>(_listings);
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
}
