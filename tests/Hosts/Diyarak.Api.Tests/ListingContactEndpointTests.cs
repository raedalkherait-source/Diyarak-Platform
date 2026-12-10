using System.Net;
using System.Text.Json;
using Diyarak.Api.Market;
using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Listing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class ListingContactEndpointTests
{
    private static readonly Guid Publisher = Guid.Parse("44444444-4444-4444-4444-444444444444");

    [Fact]
    public async Task Published_opted_in_listing_reveals_number_without_caching()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddListing(new ListingContactOptions(true, true), publish: true);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/listings/{listing.Id}/contact");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("noindex, nofollow", response.Headers.GetValues("X-Robots-Tag").Single());

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("+963912345678", body.RootElement.GetProperty("phoneNumber").GetString());
        Assert.Equal("tel:+963912345678", body.RootElement.GetProperty("callUrl").GetString());
        Assert.Equal("https://wa.me/963912345678", body.RootElement.GetProperty("whatsAppUrl").GetString());
    }

    [Fact]
    public async Task Disallowed_channel_urls_are_null()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddListing(new ListingContactOptions(false, true), publish: true);
        using HttpClient client = factory.CreateClient();

        using JsonDocument body = JsonDocument.Parse(
            await client.GetStringAsync($"/api/market/public/listings/{listing.Id}/contact"));

        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("callUrl").ValueKind);
        Assert.Equal("https://wa.me/963912345678", body.RootElement.GetProperty("whatsAppUrl").GetString());
    }

    [Fact]
    public async Task Draft_or_opted_out_listing_returns_404()
    {
        using var factory = new TestApiFactory();
        MarketListing draft = factory.AddListing(new ListingContactOptions(true, true), publish: false);
        MarketListing optedOut = factory.AddListing(null, publish: true);
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/market/public/listings/{draft.Id}/contact")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/market/public/listings/{optedOut.Id}/contact")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/market/public/listings/not-a-guid/contact")).StatusCode);
    }

    [Fact]
    public async Task Public_listing_exposes_channels_but_not_the_number()
    {
        using var factory = new TestApiFactory();
        MarketListing listing = factory.AddListing(new ListingContactOptions(false, true), publish: true);
        using HttpClient client = factory.CreateClient();

        string json = await client.GetStringAsync($"/api/market/public/listings/{listing.Id}");
        using JsonDocument body = JsonDocument.Parse(json);

        JsonElement contact = body.RootElement.GetProperty("contact");
        Assert.False(contact.GetProperty("allowCalls").GetBoolean());
        Assert.True(contact.GetProperty("allowWhatsApp").GetBoolean());
        Assert.DoesNotContain("912345678", json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Contact_route_has_stricter_per_client_limit()
    {
        using var factory = new TestApiFactory(contactPermitLimit: 2);
        MarketListing listing = factory.AddListing(new ListingContactOptions(true, false), publish: true);
        using HttpClient client = factory.CreateClient();
        string url = $"/api/market/public/listings/{listing.Id}/contact";

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/market/public/listings/{listing.Id}")).StatusCode);
    }

    [Fact]
    public void Invalid_trusted_proxy_configuration_fails_at_startup()
    {
        using var factory = new TestApiFactory(knownProxy: "not-an-ip");

        Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("172.28.0.0/24", true)]
    [InlineData("10.0.0.0/8", true)]
    [InlineData("not-a-network", false)]
    [InlineData("0.0.0.0/0", false)]
    public void Trusted_network_configuration_is_validated(string network, bool valid)
    {
        using var factory = new TestApiFactory(knownNetwork: network);

        if (valid)
            factory.CreateClient().Dispose();
        else
            Assert.ThrowsAny<InvalidOperationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData("""{ "version": 1, "contact": { "allowCalls": true, "allowWhatsApp": false } }""", true, true, false)]
    [InlineData("""{ "version": 1, "contact": null }""", true, null, null)]
    public void Update_parser_accepts_contact_options(string json, bool expectedUpdate, bool? calls, bool? whatsApp)
    {
        using JsonDocument document = JsonDocument.Parse(json);

        Assert.True(MarketListingUpdateRequestParser.TryParse(document.RootElement, out UpdateListingPatch patch));
        Assert.Equal(expectedUpdate, patch.UpdateContact);
        Assert.Equal(calls, patch.Contact?.AllowCalls);
        Assert.Equal(whatsApp, patch.Contact?.AllowWhatsApp);
    }

    [Theory]
    [InlineData("""{ "version": 1, "contact": { "allowCalls": false, "allowWhatsApp": false } }""")]
    [InlineData("""{ "version": 1, "contact": { "allowCalls": true } }""")]
    [InlineData("""{ "version": 1, "contact": { "allowCalls": "yes", "allowWhatsApp": true } }""")]
    [InlineData("""{ "version": 1, "contact": "+963912345678" }""")]
    public void Update_parser_rejects_invalid_contact_options(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);

        Assert.False(MarketListingUpdateRequestParser.TryParse(document.RootElement, out _));
    }

    private sealed class TestApiFactory(int contactPermitLimit = 30, string? knownProxy = null, string? knownNetwork = null)
        : WebApplicationFactory<Program>
    {
        private readonly ListingContactInMemoryRepository _listings = new();

        public MarketListing AddListing(ListingContactOptions? contact, bool publish)
        {
            var listing = new MarketListing(
                Guid.NewGuid(),
                Publisher,
                new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            listing.SetHeadline(new ListingHeadline("Apartment"));
            listing.SetPrice(ListingPrice.OnRequest());

            if (contact is not null)
                listing.SetContact(contact);

            if (publish)
                listing.Publish();

            _listings.Items[listing.Id] = listing;
            return listing;
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] =
                    "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                ["Authentication:Enabled"] = "false",
                ["RateLimiting:Contact:PermitLimit"] =
                    contactPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            };

            if (knownProxy is not null)
                settings["ReverseProxy:KnownProxies:0"] = knownProxy;

            if (knownNetwork is not null)
                settings["ReverseProxy:KnownNetworks:0"] = knownNetwork;

            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(settings));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(
                services =>
                {
                    services.RemoveAll<IMarketListingRepository>();
                    services.AddSingleton<IMarketListingRepository>(_listings);
                    services.RemoveAll<IMarketPropertyRepository>();
                    services.AddSingleton<IMarketPropertyRepository>(new ListingContactPropertyRepository());
                    services.RemoveAll<Diyarak.Market.Application.Photos.IListingPhotoRepository>();
                    services.AddSingleton<Diyarak.Market.Application.Photos.IListingPhotoRepository>(new EmptyListingPhotoRepository());
                    services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyRepository>();
                    services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyRepository>(new EmptyAgencyRepository());
                    services.RemoveAll<IPublisherPhoneLookup>();
                    services.AddSingleton<IPublisherPhoneLookup>(new FixedPhoneLookup());
                    services.RemoveAll<Diyarak.Market.Application.Statistics.IListingStatisticsStore>();
                    services.AddSingleton<Diyarak.Market.Application.Statistics.IListingStatisticsStore>(Statistics);
                services.RemoveAll<IExternalIdentityResolver>();
                services.AddSingleton<IExternalIdentityResolver>(new DirectResolver());
                    services.RemoveAll<IListingPhotoRepository>();
                    services.AddSingleton<IListingPhotoRepository>(new EmptyListingPhotoRepository());
                    services.RemoveAll<IAgencyRepository>();
                    services.AddSingleton<IAgencyRepository>(new EmptyAgencyRepository());
                    services.RemoveAll<IAgencyPackageRepository>();
                    services.AddSingleton<IAgencyPackageRepository>(new EmptyPackageRepository());
                    services.RemoveAll<IActiveListingCounter>();
                    services.AddSingleton<IActiveListingCounter>(new ZeroActiveListingCounter());
                    services.RemoveAll<IContractorRepository>();
                    services.AddSingleton<IContractorRepository>(new EmptyContractorRepository());
                    services.RemoveAll<IReviewRepository>();
                    services.AddSingleton<IReviewRepository>(new EmptyReviewRepository());
                    services.RemoveAll<IListingFavoriteStore>();
                    services.AddSingleton<IListingFavoriteStore>(new NullFavoriteStore());
                    services.RemoveAll<IMarketTransactionRunner>();
                    services.AddSingleton<IMarketTransactionRunner>(new PassThroughTransactionRunner());
                    services.RemoveAll<IListingStatisticsStore>();
                    services.AddSingleton<IListingStatisticsStore>(new NullStatisticsStore());
                    services.RemoveAll<ISavedSearchAlertNotifier>();
                    services.AddSingleton<ISavedSearchAlertNotifier>(new NullAlertNotifier());
                    services.RemoveAll<IOtpSender>();
                    services.AddSingleton<IOtpSender>(new NullOtpSender());
                    services.RemoveAll<IAccessTokenIssuer>();
                    services.AddSingleton<IAccessTokenIssuer>(new NullAccessTokenIssuer());
                });
        }
    }

    private sealed class FixedPhoneLookup : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(userId == Publisher ? PhoneNumber.Create("+963912345678") : null);
    }

    private sealed class ListingContactInMemoryRepository : IMarketListingRepository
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

    private sealed class ListingContactPropertyRepository : IMarketPropertyRepository
    {
        public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<MarketProperty?>(
                new MarketProperty(
                    propertyId,
                    Diyarak.Market.Property.PropertyCategory.Apartment,
                    new Diyarak.Market.Property.PropertyAddress(null, null, null, "Damascus")));

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketProperty>>([]);

        public Task AddAsync(MarketProperty property, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    internal static readonly CountingStatisticsStore Statistics = new();

    internal sealed class CountingStatisticsStore : Diyarak.Market.Application.Statistics.IListingStatisticsStore
    {
        private int _reveals;

        public int Reveals => _reveals;

        public Task IncrementAsync(Guid listingId, DateOnly day, Diyarak.Market.Application.Statistics.ListingStatistic statistic, CancellationToken cancellationToken = default)
        {
            if (statistic == Diyarak.Market.Application.Statistics.ListingStatistic.ContactReveal)
                Interlocked.Increment(ref _reveals);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingDailyStatistics>> ListDailyAsync(Guid listingId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingDailyStatistics>>([]);

        public Task<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingStatisticsTotals>> SumAsync(IReadOnlyCollection<Guid> listingIds, DateOnly from, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Diyarak.Market.Application.Statistics.ListingStatisticsTotals>>([]);
    }

    private sealed class DirectResolver : IExternalIdentityResolver
    {
        public Task<Guid?> ResolveUserIdAsync(ExternalIdentity identity, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.TryParse(identity.Subject, out Guid id) ? id : (Guid?)null);
    }

    private sealed class PassThroughTransactionRunner : IMarketTransactionRunner
    {
        public Task<Result> ExecuteAsync(Func<CancellationToken, Task<Result>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);

        public Task<Result<T>> ExecuteAsync<T>(Func<CancellationToken, Task<Result<T>>> operation, CancellationToken cancellationToken = default) =>
            operation(cancellationToken);
    }

    private sealed class EmptyListingRepository : IMarketListingRepository
    {
        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<MarketListing?>(null);

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([]);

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

    private sealed class EmptyContractorRepository : IContractorRepository
    {
        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Contractor?>(null);

        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Contractor?>(null);

        public Task<IReadOnlyList<Contractor>> ListPublishedAsync(int offset, int take, string? governorate, ContractorSpecialty? specialty, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Contractor>>([]);

        public Task AddAsync(Contractor contractor, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class EmptyReviewRepository : IReviewRepository
    {
        public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Review?>(null);

        public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Review?>(null);

        public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Review>>([]);

        public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult<(double, int)?>(null);

        public Task AddAsync(Review review, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class EmptyAgencyRepository : IAgencyRepository
    {
        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Agency?>(null);

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Agency?>(null);

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class EmptyPackageRepository : IAgencyPackageRepository
    {
        public Task<AgencyPackage?> FindByIdAsync(Guid packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgencyPackage?>(null);

        public Task<AgencyPackage?> FindActiveByAgencyAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult<AgencyPackage?>(null);

        public Task<IReadOnlyList<AgencyPackage>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgencyPackage>>([]);

        public Task AddAsync(AgencyPackage package, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(AgencyPackage package, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class ZeroActiveListingCounter : IActiveListingCounter
    {
        public Task<int> CountActiveByPublisherAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }

    private sealed class NullStatisticsStore : IListingStatisticsStore
    {
        public Task IncrementAsync(Guid listingId, DateOnly day, ListingStatistic statistic, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<ListingDailyStatistics>> ListDailyAsync(Guid listingId, DateOnly from, DateOnly to, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingDailyStatistics>>([]);

        public Task<IReadOnlyList<ListingStatisticsTotals>> SumAsync(IReadOnlyCollection<Guid> listingIds, DateOnly from, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingStatisticsTotals>>([]);
    }

    private sealed class NullAlertNotifier : ISavedSearchAlertNotifier
    {
        public Task<bool> NotifyAsync(Guid userId, int newListingCount, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class NullOtpSender : IOtpSender
    {
        public Task SendAsync(PhoneNumber phoneNumber, string code, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class NullAccessTokenIssuer : IAccessTokenIssuer
    {
        public string Issuer => "test";

        public IssuedAccessToken Issue(Guid userId) =>
            new("test-token", DateTimeOffset.UtcNow.AddMinutes(5));
    }

    private sealed class NullPhoneLookup : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PhoneNumber?>(null);
    }

    private sealed class NullFavoriteStore : IListingFavoriteStore
    {
        public Task<bool> AddAsync(Guid userId, Guid listingId, DateTimeOffset savedAt, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task RemoveAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<bool> ContainsAsync(Guid userId, Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<int> CountForListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<IReadOnlyList<PublishedListingProjection>> ListPublishedAsync(Guid userId, int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PublishedListingProjection>>([]);
    }

    private sealed class EmptyListingPhotoRepository : IListingPhotoRepository
    {
        public Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingPhoto>>([]);

        public Task<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>> ListByListingsAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>>(new Dictionary<Guid, IReadOnlyList<ListingPhoto>>());

        public Task<ListingPhoto?> FindAsync(Guid listingId, Guid photoId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ListingPhoto?>(null);

        public Task<bool> TryAddAsync(ListingPhoto photo, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task DeleteAsync(ListingPhoto photo, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }
}
