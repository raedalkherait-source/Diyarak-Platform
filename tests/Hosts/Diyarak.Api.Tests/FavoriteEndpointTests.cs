using System.Net;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class FavoriteEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Unauthenticated_request_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/favorites")).StatusCode);
    }

    [Fact]
    public async Task Add_favorite_returns_204()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsync($"/api/market/favorites/{listing.Id}", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(factory.Favorites.Store.ContainsKey((UserId, listing.Id)));
    }

    [Fact]
    public async Task Get_status_returns_true_after_add()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing();
        using HttpClient client = factory.ClientFor(UserId);

        await client.PutAsync($"/api/market/favorites/{listing.Id}", null);
        string json = await client.GetStringAsync($"/api/market/favorites/{listing.Id}");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.True(body.RootElement.GetProperty("isFavorite").GetBoolean());
    }

    [Fact]
    public async Task Get_status_returns_false_when_not_favorited()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing();
        using HttpClient client = factory.ClientFor(UserId);

        string json = await client.GetStringAsync($"/api/market/favorites/{listing.Id}");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.False(body.RootElement.GetProperty("isFavorite").GetBoolean());
    }

    [Fact]
    public async Task Remove_favorite_returns_204()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing();
        using HttpClient client = factory.ClientFor(UserId);

        await client.PutAsync($"/api/market/favorites/{listing.Id}", null);
        HttpResponseMessage response = await client.DeleteAsync($"/api/market/favorites/{listing.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(factory.Favorites.Store.ContainsKey((UserId, listing.Id)));
    }

    [Fact]
    public async Task Remove_non_existing_favorite_returns_204()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);
        var listingId = Guid.NewGuid();

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/favorites/{listingId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Add_favorite_for_non_published_listing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);
        var missingId = Guid.NewGuid();

        HttpResponseMessage response = await client.PutAsync($"/api/market/favorites/{missingId}", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_listing_id_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsync("/api/market/favorites/not-a-guid", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task List_favorites_returns_empty_page()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        string json = await client.GetStringAsync("/api/market/favorites");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(body.RootElement.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task Favorites_response_has_no_store_cache_control()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/favorites");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task A_saved_listing_tells_its_earlier_price_only_when_it_has_changed()
    {
        using var factory = new TestApiFactory();
        var earlier = ListingPrice.Known(new Money(50_000, Currency.Create("USD")));
        foreach (ListingPrice? saved in new[] { earlier, ListingPrice.OnRequest(), null })
        {
            MarketListing listing = factory.AddPublishedListing();
            factory.Favorites.Published.Add(new PublishedListingProjection(
                listing,
                new MarketProperty(listing.SubjectReference.SubjectId, PropertyCategory.Apartment, new PropertyAddress(null, null, null, "دمشق")))
            {
                SavedPrice = saved,
            });
        }

        using HttpClient client = factory.ClientFor(UserId);
        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync("/api/market/favorites"));

        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal(50_000, items[0].GetProperty("savedPrice").GetProperty("amount").GetDecimal());
        Assert.All(items[1..], item => Assert.False(item.TryGetProperty("savedPrice", out _)));
    }

    /// <summary>ADR-0258: the same amount was called a changed price, because the listing says that it is negotiable.</summary>
    [Fact]
    public async Task A_saved_listing_with_a_negotiable_price_has_not_changed()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing();
        var amount = new Money(50_000, Currency.Create("USD"));
        listing.SetPrice(ListingPrice.Known(amount, isNegotiable: true));
        factory.Favorites.Published.Add(new PublishedListingProjection(
            listing,
            new MarketProperty(listing.SubjectReference.SubjectId, PropertyCategory.Apartment, new PropertyAddress(null, null, null, "دمشق")))
        {
            SavedPrice = ListingPrice.Known(amount),
        });

        using HttpClient client = factory.ClientFor(UserId);
        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync("/api/market/favorites"));

        Assert.False(Assert.Single(body.RootElement.GetProperty("items").EnumerateArray()).TryGetProperty("savedPrice", out _));
    }

    [Fact]
    public async Task News_name_changed_prices_and_what_ended()
    {
        using var factory = new TestApiFactory();
        factory.Favorites.PriceChanges.Add(new FavoritePriceChange(
            Guid.NewGuid(), "شقة في المزة", ListingPrice.Known(new Money(50_000, Currency.Create("USD"))), ListingPrice.OnRequest()));
        factory.Favorites.Ended.Add(new EndedFavorite(Guid.NewGuid(), "محل", ListingClosureReason.Rented, DateTimeOffset.UnixEpoch));
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/favorites/news");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement change = Assert.Single(body.RootElement.GetProperty("priceChanges").EnumerateArray());
        Assert.Equal(["listingId", "headline", "savedPrice", "price"], change.EnumerateObject().Select(property => property.Name));
        Assert.Equal(50_000, change.GetProperty("savedPrice").GetProperty("amount").GetDecimal());
        Assert.True(change.GetProperty("price").GetProperty("isOnRequest").GetBoolean());
        Assert.Equal("Rented", Assert.Single(body.RootElement.GetProperty("ended").EnumerateArray()).GetProperty("reason").GetString());

        using HttpClient visitor = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/market/favorites/news")).StatusCode);
    }

    [Fact]
    public async Task Ended_favorites_say_what_happened_and_are_never_cached()
    {
        var savedAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
        var sold = new EndedFavorite(Guid.NewGuid(), "شقة في المزة", ListingClosureReason.Sold, savedAt);
        using var factory = new TestApiFactory();
        factory.Favorites.Ended.Add(sold);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/favorites/ended");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(["listingId", "headline", "reason", "savedAt"], item.EnumerateObject().Select(property => property.Name));
        Assert.Equal((sold.ListingId, "شقة في المزة", "Sold", savedAt), (item.GetProperty("listingId").GetGuid(), item.GetProperty("headline").GetString(), item.GetProperty("reason").GetString(), item.GetProperty("savedAt").GetDateTimeOffset()));

        using HttpClient other = factory.ClientFor(Guid.NewGuid());
        using JsonDocument others = JsonDocument.Parse(await other.GetStringAsync("/api/market/favorites/ended"));
        Assert.Equal(0, others.RootElement.GetProperty("items").GetArrayLength());

        using HttpClient visitor = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/market/favorites/ended")).StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryListings _listings = new();

        public InMemoryFavoriteStore Favorites { get; } = new();

        public MarketListing AddPublishedListing()
        {
            var listing = new MarketListing(
                Guid.NewGuid(),
                Guid.NewGuid(),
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
            services.RemoveAll<IListingFavoriteStore>();
            services.AddSingleton<IListingFavoriteStore>(Favorites);
        }
    }

    private sealed class InMemoryListings : IMarketListingRepository
    {
        public Dictionary<Guid, MarketListing> Items { get; } = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([.. Items.Values]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    internal sealed class InMemoryFavoriteStore : IListingFavoriteStore
    {
        public Dictionary<(Guid UserId, Guid ListingId), DateTimeOffset> Store { get; } = [];

        public Task<bool> AddAsync(Guid userId, Guid listingId, Diyarak.Market.Listing.ListingPrice? price, DateTimeOffset savedAt, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(Store.TryAdd((userId, listingId), savedAt));
        }

        public Task RemoveAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default)
        {
            Store.Remove((userId, listingId));
            return Task.CompletedTask;
        }

        public Task<int> CountPublishedAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.Keys.Count(k => k.UserId == userId));

        public Task<bool> ContainsAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.ContainsKey((userId, listingId)));

        public Task<int> CountForListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Store.Keys.Count(k => k.ListingId == listingId));

        public Task<IReadOnlyList<PublishedListingProjection>> ListPublishedAsync(Guid userId, int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublishedListingProjection>>(Published);

        public List<PublishedListingProjection> Published { get; } = [];

        public List<EndedFavorite> Ended { get; } = [];

        public List<FavoritePriceChange> PriceChanges { get; } = [];

        public Task<IReadOnlyList<FavoritePriceChange>> ListPriceChangesAsync(Guid userId, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<FavoritePriceChange>>(userId == UserId ? PriceChanges : []);

        public Task<IReadOnlyList<EndedFavorite>> ListEndedAsync(Guid userId, DateTimeOffset closedAfter, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<EndedFavorite>>(userId == UserId ? Ended : []);
    }
}
