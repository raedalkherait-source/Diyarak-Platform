using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Listing;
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
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class PaymentEndpointTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";
    private static readonly SymmetricSecurityKey SigningKey = new(Enumerable.Range(7, 32).Select(static v => (byte)v).ToArray());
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

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly InMemoryListings _listings = new();
        private readonly InMemoryPaymentOrderStore _orders = new();
        private readonly InMemoryPromotionStore _promotions = new();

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

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IExternalIdentityResolver>();
                services.AddSingleton<IExternalIdentityResolver>(new DirectResolver());
                services.RemoveAll<IMarketListingRepository>();
                services.AddSingleton<IMarketListingRepository>(_listings);
                services.RemoveAll<IMarketPropertyRepository>();
                services.AddSingleton<IMarketPropertyRepository>(new AnyProperty());
                services.RemoveAll<Diyarak.Market.Application.Photos.IListingPhotoRepository>();
                services.AddSingleton<Diyarak.Market.Application.Photos.IListingPhotoRepository>(new EmptyListingPhotoRepository());
                services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyRepository>();
                services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyRepository>(new EmptyAgencyRepository());
                services.RemoveAll<IPaymentOrderStore>();
                services.AddSingleton<IPaymentOrderStore>(_orders);
                services.RemoveAll<IListingPromotionStore>();
                services.AddSingleton<IListingPromotionStore>(_promotions);
                services.RemoveAll<IMarketTransactionRunner>();
                services.AddSingleton<IMarketTransactionRunner>(new PassThroughTransactionRunner());
                services.RemoveAll<Diyarak.Market.Application.Favorites.IListingFavoriteStore>();
                services.AddSingleton<Diyarak.Market.Application.Favorites.IListingFavoriteStore>(new NullFavoriteStore());
                services.RemoveAll<Diyarak.Market.Application.Statistics.IListingStatisticsStore>();
                services.AddSingleton<Diyarak.Market.Application.Statistics.IListingStatisticsStore>(new NullStatisticsStore());
                services.RemoveAll<Diyarak.Market.Application.SavedSearches.ISavedSearchAlertNotifier>();
                services.AddSingleton<Diyarak.Market.Application.SavedSearches.ISavedSearchAlertNotifier>(new NullAlertNotifier());
                services.RemoveAll<IOtpSender>();
                services.AddSingleton<IOtpSender>(new NullOtpSender());
                services.RemoveAll<IAccessTokenIssuer>();
                services.AddSingleton<IAccessTokenIssuer>(new NullAccessTokenIssuer());
                services.RemoveAll<IPublisherPhoneLookup>();
                services.AddSingleton<IPublisherPhoneLookup>(new Phones());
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

    private sealed class DirectResolver : IExternalIdentityResolver
    {
        public Task<Guid?> ResolveUserIdAsync(ExternalIdentity identity, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.TryParse(identity.Subject, out Guid id) ? id : (Guid?)null);
    }

    private sealed class Phones : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PhoneNumber?>(
                userId == ModeratorId ? PhoneNumber.Create(ModeratorPhone) : null);
    }

    private sealed class PassThroughTransactionRunner : IMarketTransactionRunner
    {
        public Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);

        public Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);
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

    private sealed class AnyProperty : IMarketPropertyRepository
    {
        public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<MarketProperty?>(
                new MarketProperty(propertyId, Diyarak.Market.Property.PropertyCategory.Apartment,
                    new Diyarak.Market.Property.PropertyAddress(null, null, null, "Damascus")));

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketProperty>>([]);

        public Task AddAsync(MarketProperty property, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryPaymentOrderStore : IPaymentOrderStore
    {
        private readonly Dictionary<Guid, PaymentOrder> _orders = [];

        public Task AddAsync(PaymentOrder order, CancellationToken cancellationToken = default)
        {
            _orders[order.Id] = order;
            return Task.CompletedTask;
        }

        public Task<PaymentOrder?> FindAsync(Guid orderId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_orders.GetValueOrDefault(orderId));

        public Task<IReadOnlyList<PaymentOrder>> ListByUserAsync(Guid userId, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PaymentOrder>>([.. _orders.Values.Where(o => o.UserId == userId).Take(take)]);

        public Task<IReadOnlyList<PaymentOrder>> ListByStatusAsync(PaymentOrderStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PaymentOrder>>([.. _orders.Values.Where(o => o.Status == status).Take(take)]);

        public Task<bool> HasPendingForListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_orders.Values.Any(o => o.ListingId == listingId && o.Status == PaymentOrderStatus.Pending));

        public Task<bool> TrySaveDecisionAsync(PaymentOrder order, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryPromotionStore : IListingPromotionStore
    {
        public Task<DateTimeOffset?> FindActiveUntilAsync(Guid listingId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult<DateTimeOffset?>(null);

        public Task AddAsync(Guid listingId, Guid orderId, DateTimeOffset startsAt, DateTimeOffset endsAt, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class NullFavoriteStore : Diyarak.Market.Application.Favorites.IListingFavoriteStore
    {
        public Task<bool> AddAsync(Guid userId, Guid listingId, DateTimeOffset savedAt, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RemoveAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task<bool> ContainsAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task<int> CountForListingAsync(Guid listingId, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task<IReadOnlyList<PublishedListingProjection>> ListPublishedAsync(Guid userId, int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublishedListingProjection>>([]);
    }

    private sealed class NullStatisticsStore : Diyarak.Market.Application.Statistics.IListingStatisticsStore
    {
        public Task IncrementAsync(Guid listingId, DateOnly day, Diyarak.Market.Application.Statistics.ListingStatistic statistic, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingDailyStatistics>> ListDailyAsync(Guid listingId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingDailyStatistics>>([]);
        public Task<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingStatisticsTotals>> SumAsync(IReadOnlyCollection<Guid> listingIds, DateOnly from, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingStatisticsTotals>>([]);
    }

    private sealed class NullAlertNotifier : Diyarak.Market.Application.SavedSearches.ISavedSearchAlertNotifier
    {
        public Task<bool> NotifyAsync(Guid userId, int newListingCount, CancellationToken cancellationToken = default) => Task.FromResult(true);
    }

    private sealed class NullOtpSender : IOtpSender
    {
        public Task SendAsync(PhoneNumber phoneNumber, string code, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class NullAccessTokenIssuer : IAccessTokenIssuer
    {
        public string Issuer => "test";
        public IssuedAccessToken Issue(Guid userId) => new("test-token", DateTimeOffset.UtcNow.AddMinutes(5));
    }
}
