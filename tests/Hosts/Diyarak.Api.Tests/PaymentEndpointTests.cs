using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Api.Tests;

public sealed class PaymentEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid ModeratorId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private const string ModeratorPhone = "+963911222333";

    [Fact]
    public async Task Catalog_returns_configured_products_and_methods()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        string json = await client.GetStringAsync("/api/market/payments/catalog");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.True(body.RootElement.GetProperty("products").GetArrayLength() > 0);
        Assert.True(body.RootElement.GetProperty("methods").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Catalog_has_no_store_cache()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/payments/catalog");

        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Featured_periods_are_news_from_three_days_before_their_end_to_a_week_after()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);
        var promotions = (InMemoryPromotions)factory.Services.GetRequiredService<IListingPromotionStore>();

        foreach ((double days, int expected) in new[] { (4.0, 0), (2.9, 1), (-6.9, 1), (-7.1, 0) })
        {
            promotions.Ending = (UserId, new FeaturedPeriodEnd(Guid.NewGuid(), "شقة", TimeProvider.System.GetUtcNow().AddDays(days)));
            using JsonDocument news = JsonDocument.Parse(await client.GetStringAsync("/api/market/payments/news"));
            Assert.Equal(expected, news.RootElement.GetProperty("items").GetArrayLength());
        }

        promotions.Ending = (ModeratorId, new FeaturedPeriodEnd(Guid.NewGuid(), "لغيره", TimeProvider.System.GetUtcNow()));
        Assert.Equal("""{"items":[]}""", await client.GetStringAsync("/api/market/payments/news"));
        using HttpClient visitor = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/market/payments/news")).StatusCode);
    }

    [Fact]
    public async Task Create_order_returns_201()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/payments/orders", new
        {
            listingId = listing.Id.ToString(),
            product = "FeaturedListing7Days",
            method = "BankTransfer",
            reference = "TXN-12345",
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Pending", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(7, body.RootElement.GetProperty("days").GetInt32());
    }

    [Fact]
    public async Task Create_order_for_nonexistent_listing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/payments/orders", new
        {
            listingId = Guid.NewGuid().ToString(),
            product = "FeaturedListing7Days",
            method = "BankTransfer",
            reference = "TXN-99999",
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_order_with_invalid_product_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/payments/orders", new
        {
            listingId = Guid.NewGuid().ToString(),
            product = "InvalidProduct",
            method = "BankTransfer",
            reference = "TXN-00000",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task My_orders_returns_empty_list()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        string json = await client.GetStringAsync("/api/market/payments/orders");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task My_orders_returns_created_order()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        await client.PostAsJsonAsync("/api/market/payments/orders", new
        {
            listingId = listing.Id.ToString(),
            product = "FeaturedListing7Days",
            method = "SyriatelCash",
            reference = "WAL-55555",
        });

        string json = await client.GetStringAsync("/api/market/payments/orders");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.Equal(1, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Promotion_endpoint_returns_null_when_not_featured()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        string json = await client.GetStringAsync($"/api/market/listings/{listing.Id}/promotion");
        using JsonDocument body = JsonDocument.Parse(json);

        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("featuredUntil").ValueKind);
    }

    [Fact]
    public async Task Unauthenticated_catalog_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/market/payments/catalog")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_pending_order_returns_409()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        var payload = new
        {
            listingId = listing.Id.ToString(),
            product = "FeaturedListing7Days",
            method = "BankTransfer",
            reference = "TXN-FIRST",
        };
        await client.PostAsJsonAsync("/api/market/payments/orders", payload);

        HttpResponseMessage second = await client.PostAsJsonAsync("/api/market/payments/orders", new
        {
            listingId = listing.Id.ToString(),
            product = "FeaturedListing30Days",
            method = "BankTransfer",
            reference = "TXN-SECOND",
        });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Another_user_cannot_order_or_read_promotion_of_a_listing()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient stranger = factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage order = await stranger.PostAsJsonAsync("/api/market/payments/orders", new
        {
            ListingId = listing.Id.ToString(),
            Product = "FeaturedListing7Days",
            Method = "BankTransfer",
            Reference = "TX-1",
        });

        Assert.Equal(HttpStatusCode.NotFound, order.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/api/market/listings/{listing.Id}/promotion")).StatusCode);
    }

    [Fact]
    public async Task Ordinary_user_cannot_list_or_decide_payment_orders()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/moderation/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync($"/api/moderation/payments/{Guid.NewGuid()}/confirm", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/moderation/payments/{Guid.NewGuid()}/reject", new { Note = "x" })).StatusCode);
    }

    [Fact]
    public async Task Moderators_see_the_listings_status_and_confirm_only_while_it_is_shown()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddPublishedListing(UserId);
        using HttpClient owner = factory.ClientFor(UserId);
        using HttpClient moderator = factory.ClientFor(ModeratorId);
        HttpResponseMessage created = await owner.PostAsJsonAsync("/api/market/payments/orders", new
        {
            listingId = listing.Id.ToString(),
            product = "FeaturedListing7Days",
            method = "BankTransfer",
            reference = "TXN-1",
        });
        using JsonDocument order = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Assert.False(order.RootElement.TryGetProperty("listingStatus", out _));
        string confirm = $"/api/moderation/payments/{order.RootElement.GetProperty("orderId").GetString()}/confirm";

        listing.Pause();
        using (JsonDocument pending = JsonDocument.Parse(await moderator.GetStringAsync("/api/moderation/payments")))
        {
            JsonElement item = Assert.Single(pending.RootElement.GetProperty("items").EnumerateArray());
            Assert.Equal(("Paused", "TXN-1"), (item.GetProperty("listingStatus").GetString(), item.GetProperty("reference").GetString()));
        }

        HttpResponseMessage refused = await moderator.PostAsync(confirm, null);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains(PaymentErrors.ListingNotShown.Code, await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        listing.Resume();
        Assert.Equal(HttpStatusCode.OK, (await moderator.PostAsync(confirm, null)).StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryListings _listings = new();
        private readonly InMemoryPaymentOrderStore _orders;
        private readonly InMemoryPromotions _promotions = new();

        public TestApiFactory() => _orders = new InMemoryPaymentOrderStore(_listings);

        public MarketListing AddPublishedListing(Guid publisherUserId)
        {
            var listing = new MarketListing(
                Guid.NewGuid(), publisherUserId,
                new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            listing.SetHeadline(new ListingHeadline("Test property"));
            listing.SetPrice(ListingPrice.OnRequest());
            listing.Publish();
            _listings.Items[listing.Id] = listing;
            return listing;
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
                    ["Moderation:ModeratorPhoneNumbers:0"] = ModeratorPhone,
                    ["Payments:Products:FeaturedListing7Days:Amount"] = "50000",
                    ["Payments:Products:FeaturedListing7Days:Currency"] = "SYP",
                    ["Payments:Products:FeaturedListing30Days:Amount"] = "150000",
                    ["Payments:Products:FeaturedListing30Days:Currency"] = "SYP",
                    ["Payments:Methods:BankTransfer"] = "Transfer to account 123456",
                    ["Payments:Methods:SyriatelCash"] = "Send to 0911222333",
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IMarketListingRepository>();
            services.AddSingleton<IMarketListingRepository>(_listings);
            services.RemoveAll<IPaymentOrderStore>();
            services.AddSingleton<IPaymentOrderStore>(_orders);
            services.RemoveAll<IListingPromotionStore>();
            services.AddSingleton<IListingPromotionStore>(_promotions);
            services.RemoveAll<Diyarak.Market.Application.Favorites.IListingFavoriteStore>();
            services.AddSingleton<Diyarak.Market.Application.Favorites.IListingFavoriteStore>(new NullFavoriteStore());
            services.RemoveAll<IPublisherPhoneLookup>();
            services.AddSingleton<IPublisherPhoneLookup>(new Phones());
        }
    }

    private sealed class Phones : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PhoneNumber?>(
                userId == ModeratorId ? PhoneNumber.Create(ModeratorPhone) : null);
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

    private sealed class InMemoryPaymentOrderStore(InMemoryListings listings) : IPaymentOrderStore
    {
        private readonly Dictionary<Guid, PaymentOrder> _orders = [];

        public Task<bool> TryAddAsync(PaymentOrder order, CancellationToken cancellationToken = default)
        {
            _orders[order.Id] = order;
            return Task.FromResult(true);
        }

        public Task<PaymentOrder?> FindAsync(Guid orderId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_orders.GetValueOrDefault(orderId) is { } found
                ? PaymentOrder.Restore(found.Id, found.UserId, found.Product, found.ListingId, found.Price, found.Method, found.PayerReference, found.CreatedAt, found.Status, found.DecisionNote, found.DecidedAt, found.DecidedBy)
                : null);

        public Task<IReadOnlyList<PaymentOrder>> ListByUserAsync(Guid userId, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PaymentOrder>>([.. _orders.Values.Where(o => o.UserId == userId).Take(take)]);

        public Task<IReadOnlyList<PendingPaymentOrder>> ListPendingAsync(int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PendingPaymentOrder>>(
                [.. _orders.Values.Where(o => o.Status == PaymentOrderStatus.Pending).Take(take)
                    .Select(o => new PendingPaymentOrder(o, listings.Items.GetValueOrDefault(o.ListingId)?.Status))]);

        public Task<bool> HasPendingForListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_orders.Values.Any(o => o.ListingId == listingId && o.Status == PaymentOrderStatus.Pending));

        public Task<bool> TrySaveDecisionAsync(PaymentOrder order, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
