using System.Net;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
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
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class GetPublishedListingEndpointTests
{
    [Fact]
    public async Task Public_route_is_mapped_when_authentication_is_disabled()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Public_route_does_not_require_access_token_when_authentication_is_enabled()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: true);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_with_malformed_listing_identifier_returns_400()
    {
        using var factory = new TestApiFactory(
            listing: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            "/api/market/public/listings/not-a-guid");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            GetListingErrors.InvalidIdentifier.Code);
        Assert.Equal(0, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_missing_listing_returns_404()
    {
        using var factory = new TestApiFactory(
            listing: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            GetListingErrors.NotFound.Code);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_draft_listing_returns_concealed_404()
    {
        MarketListing listing = CreateReadyDraftListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            GetListingErrors.NotFound.Code);
        Assert.Equal(1, factory.ListingRepository.FindCallCount);
    }

    [Fact]
    public async Task Get_published_listing_returns_public_projection_only()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;
        AssertPublicListingContract(root);

        // Exact coordinates never leave the API; only the snapped grid point does (ADR-0065).
        JsonElement approximate = root.GetProperty("property").GetProperty("location").GetProperty("approximate");
        Assert.Equal(33.512, approximate.GetProperty("latitude").GetDouble());
        Assert.Equal(36.276, approximate.GetProperty("longitude").GetDouble());
        Assert.Equal(500, approximate.GetProperty("radiusMeters").GetInt32());
        Assert.DoesNotContain("33.51234", body, StringComparison.Ordinal);
        Assert.DoesNotContain("36.27654", body, StringComparison.Ordinal);

        Assert.Equal(
            listing.Id,
            root.GetProperty("listingId").GetGuid());
        Assert.Equal(
            "Owner",
            root.GetProperty("context")
                .GetProperty("publishingRole")
                .GetString());
        Assert.Equal(
            "Sell",
            root.GetProperty("context")
                .GetProperty("transactionIntent")
                .GetString());
        Assert.Equal(
            "Property for sale",
            root.GetProperty("headline").GetString());
        Assert.True(
            root.GetProperty("price")
                .GetProperty("isOnRequest")
                .GetBoolean());
        Assert.Equal(
            "2026-10-01",
            root.GetProperty("availableFromDate").GetString());

        JsonElement property = root.GetProperty("property");
        Assert.Equal("Apartment", property.GetProperty("category").GetString());
        Assert.Equal(
            "Berlin",
            property.GetProperty("location").GetProperty("city").GetString());
        Assert.Equal(
            "10115",
            property.GetProperty("location").GetProperty("postalCode").GetString());

        Assert.False(root.TryGetProperty("version", out _));
        Assert.False(root.TryGetProperty("status", out _));
        Assert.False(root.TryGetProperty("subject", out _));
        Assert.False(root.TryGetProperty("publisherUserId", out _));

        Assert.False(property.TryGetProperty("id", out _));
        Assert.False(property.TryGetProperty("propertyId", out _));
        Assert.False(property.TryGetProperty("ownerUserId", out _));
        Assert.False(property.TryGetProperty("version", out _));
        Assert.False(property.TryGetProperty("subjectId", out _));
        Assert.False(property.TryGetProperty("subjectType", out _));
        Assert.False(property.TryGetProperty("street", out _));
        Assert.False(property.TryGetProperty("houseNumber", out _));
        Assert.False(property.TryGetProperty("coordinates", out _));
        Assert.False(property.GetProperty("location").TryGetProperty("street", out _));
        Assert.False(property.GetProperty("location").TryGetProperty("houseNumber", out _));
        Assert.False(property.GetProperty("location").TryGetProperty("coordinates", out _));
    }

    [Fact]
    public async Task Published_listing_200_uses_public_no_cache_policy()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(
            response.Headers.CacheControl is
            { Public: true, NoCache: true, NoStore: false });
    }

    [Fact]
    public async Task Published_listing_304_uses_public_no_cache_policy()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage initialResponse = await SendGetAsync(
            client,
            listing.Id);
        string entityTag = Assert.Single(
            initialResponse.Headers.GetValues("ETag"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id,
            entityTag);

        Assert.Equal(HttpStatusCode.NotModified, response.StatusCode);
        Assert.True(
            response.Headers.CacheControl is
            { Public: true, NoCache: true, NoStore: false });
    }

    [Fact]
    public async Task Public_listing_404_uses_no_store_policy()
    {
        using var factory = new TestApiFactory(
            listing: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(
            response.Headers.CacheControl is { NoStore: true });
    }

    [Fact]
    public async Task Get_published_listing_returns_opaque_strong_etag()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string entityTag = Assert.Single(
            response.Headers.GetValues("ETag"));

        Assert.StartsWith("\"", entityTag);
        Assert.EndsWith("\"", entityTag);
        Assert.DoesNotContain("W/", entityTag);
        Assert.False(
            entityTag.Contains(
                listing.Id.ToString("N"),
                StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Get_with_matching_if_none_match_returns_304_without_body()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage initialResponse = await SendGetAsync(
            client,
            listing.Id);
        string entityTag = Assert.Single(
            initialResponse.Headers.GetValues("ETag"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id,
            entityTag);

        Assert.Equal(
            HttpStatusCode.NotModified,
            response.StatusCode);
        Assert.Equal(
            entityTag,
            Assert.Single(response.Headers.GetValues("ETag")));
        Assert.Equal(
            string.Empty,
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Get_with_weak_matching_if_none_match_returns_304()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage initialResponse = await SendGetAsync(
            client,
            listing.Id);
        string entityTag = Assert.Single(
            initialResponse.Headers.GetValues("ETag"));

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id,
            $"W/{entityTag}");

        Assert.Equal(
            HttpStatusCode.NotModified,
            response.StatusCode);
    }

    [Fact]
    public async Task Get_with_if_none_match_wildcard_returns_304()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id,
            "*");

        Assert.Equal(
            HttpStatusCode.NotModified,
            response.StatusCode);
        Assert.True(response.Headers.Contains("ETag"));
    }

    [Fact]
    public async Task Get_with_non_matching_if_none_match_returns_200_with_current_etag()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id,
            "\"different\"");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("ETag"));
    }

    [Fact]
    public async Task Published_listing_etag_changes_when_persisted_version_changes()
    {
        Guid listingId = Guid.NewGuid();
        MarketListing firstVersion = CreatePublishedListing(
            listingId,
            version: 3);
        MarketListing secondVersion = CreatePublishedListing(
            listingId,
            version: 4);

        string firstEntityTag;
        using (var factory = new TestApiFactory(
                   firstVersion,
                   authenticationEnabled: false))
        using (HttpClient client = factory.CreateClient())
        {
            HttpResponseMessage response = await SendGetAsync(
                client,
                listingId);
            firstEntityTag = Assert.Single(
                response.Headers.GetValues("ETag"));
        }

        string secondEntityTag;
        using (var factory = new TestApiFactory(
                   secondVersion,
                   authenticationEnabled: false))
        using (HttpClient client = factory.CreateClient())
        {
            HttpResponseMessage response = await SendGetAsync(
                client,
                listingId);
            secondEntityTag = Assert.Single(
                response.Headers.GetValues("ETag"));
        }

        Assert.NotEqual(firstEntityTag, secondEntityTag);
    }

    [Fact]
    public async Task Public_listing_response_is_not_forced_no_store()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: true);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendGetAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.CacheControl is { NoStore: true });
    }

    [Fact]
    public async Task Head_published_listing_returns_200_without_body_and_matches_get_etag()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: true);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage getResponse = await SendGetAsync(
            client,
            listing.Id);
        string entityTag = Assert.Single(
            getResponse.Headers.GetValues("ETag"));

        HttpResponseMessage response = await SendHeadAsync(
            client,
            listing.Id);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            entityTag,
            Assert.Single(response.Headers.GetValues("ETag")));
        Assert.Equal(
            string.Empty,
            await response.Content.ReadAsStringAsync());
        Assert.True(
            response.Headers.CacheControl is
            { Public: true, NoCache: true, NoStore: false });
    }

    [Fact]
    public async Task Head_with_matching_if_none_match_returns_304_without_body()
    {
        MarketListing listing = CreatePublishedListing();
        using var factory = new TestApiFactory(
            listing,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage initialResponse = await SendGetAsync(
            client,
            listing.Id);
        string entityTag = Assert.Single(
            initialResponse.Headers.GetValues("ETag"));

        HttpResponseMessage response = await SendHeadAsync(
            client,
            listing.Id,
            entityTag);

        Assert.Equal(HttpStatusCode.NotModified, response.StatusCode);
        Assert.Equal(
            entityTag,
            Assert.Single(response.Headers.GetValues("ETag")));
        Assert.Equal(
            string.Empty,
            await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Head_missing_listing_returns_404_without_body_and_no_store()
    {
        using var factory = new TestApiFactory(
            listing: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendHeadAsync(
            client,
            Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(
            string.Empty,
            await response.Content.ReadAsStringAsync());
        Assert.True(
            response.Headers.CacheControl is { NoStore: true });
    }

    private static async Task<HttpResponseMessage> SendGetAsync(
        HttpClient client,
        Guid listingId,
        string? ifNoneMatch = null)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/market/public/listings/{listingId}");

        if (ifNoneMatch is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "If-None-Match",
                ifNoneMatch);
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SendHeadAsync(
        HttpClient client,
        Guid listingId,
        string? ifNoneMatch = null)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Head,
            $"/api/market/public/listings/{listingId}");

        if (ifNoneMatch is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "If-None-Match",
                ifNoneMatch);
        }

        return await client.SendAsync(request);
    }

    private static void AssertPublicListingContract(JsonElement listing)
    {
        Assert.Equal(
            [
                "listingId",
                "context",
                "headline",
                "price",
                "property",
                "availableFromDate",
                "photos",
                "contact",
                "agency",
                "featured",
            ],
            listing.EnumerateObject().Select(property => property.Name).ToArray());

        Assert.Equal(
            [
                "publishingRole",
                "transactionIntent",
            ],
            listing.GetProperty("context").EnumerateObject().Select(property => property.Name).ToArray());

        Assert.Equal(
            [
                "isOnRequest",
                "amount",
                "currency",
            ],
            listing.GetProperty("price").EnumerateObject().Select(property => property.Name).ToArray());

        JsonElement property = listing.GetProperty("property");

        Assert.Equal(
            [
                "category",
                "location",
                "livingArea",
                "totalRooms",
                "bedroomCount",
                "bathroomCount",
                "furnishingQuality",
                "features",
                "constructionYear",
                "commercialSubtype",
                "parkingSpaceCount",
                "legalTitleType",
                "finishingLevel",
                "floorNumber",
                "buildingFloorCount",
            ],
            property.EnumerateObject().Select(item => item.Name).ToArray());

        Assert.Equal(
            [
                "city",
                "postalCode",
                "governorate",
                "district",
                "approximate",
            ],
            property.GetProperty("location").EnumerateObject().Select(item => item.Name).ToArray());

        if (property.GetProperty("livingArea").ValueKind == JsonValueKind.Object)
        {
            Assert.Equal(
                [
                    "value",
                    "unit",
                ],
                property.GetProperty("livingArea").EnumerateObject().Select(item => item.Name).ToArray());
        }
    }
    private static async Task AssertProblemCodeAsync(
        HttpResponseMessage response,
        string expectedCode)
    {
        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;

        Assert.Equal(
            expectedCode,
            root.GetProperty("code").GetString());
        Assert.False(
            string.IsNullOrWhiteSpace(
                root.GetProperty("traceId").GetString()));
    }

    private static MarketListing CreateReadyDraftListing(
        Guid? listingId = null,
        long version = MarketListing.InitialVersion)
    {
        var listing = MarketListing.Restore(
            listingId ?? Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingSubjectReference(
                Guid.NewGuid(),
                MarketListingSubjectTypes.Property),
            version);

        listing.SetContext(
            new ListingContext(
                PublishingRole.Owner,
                TransactionIntent.Sell));
        listing.SetHeadline(
            new ListingHeadline("Property for sale"));
        listing.SetPrice(ListingPrice.OnRequest());
        listing.SetAvailableFromDate(
            new ListingAvailableFromDate(
                new DateOnly(2026, 10, 1)));

        return listing;
    }

    private static MarketListing CreatePublishedListing(
        Guid? listingId = null,
        long version = MarketListing.InitialVersion)
    {
        MarketListing listing = CreateReadyDraftListing(
            listingId,
            version);
        listing.Publish();
        return listing;
    }

    private static MarketProperty CreateProperty(Guid propertyId) =>
        new(
            propertyId,
            PropertyCategory.Apartment,
            new PropertyAddress(
                "Test Street",
                "1",
                "10115",
                "Berlin",
                new Diyarak.Platform.Domain.Primitives.GeoCoordinate(33.51234, 36.27654)));

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly bool _authenticationEnabled;

        public TestApiFactory(
            MarketListing? listing,
            bool authenticationEnabled)
        {
            _authenticationEnabled = authenticationEnabled;
            ListingRepository =
                new StubMarketListingRepository(listing);
            PropertyRepository =
                new StubMarketPropertyRepository(
                    listing is null
                        ? null
                        : CreateProperty(listing.SubjectReference.SubjectId));
        }

        public StubMarketListingRepository ListingRepository { get; }

        public StubMarketPropertyRepository PropertyRepository { get; }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(
                configuration =>
                {
                    configuration.AddInMemoryCollection(
                        new Dictionary<string, string?>
                        {
                            ["ConnectionStrings:Postgres"] =
                                "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                            ["Authentication:Enabled"] =
                                _authenticationEnabled.ToString(),
                            ["Authentication:Issuer"] =
                                "https://issuer.example.test",
                            ["Authentication:Audience"] =
                                "diyarak-api",
                            ["Authentication:RequireHttpsMetadata"] =
                                "true",
                            ["Cors:AllowedOrigins:0"] =
                                "http://localhost:5173",
                        });
                });

            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(
            IWebHostBuilder builder)
        {
            builder.ConfigureServices(
                services =>
                {
                    services.RemoveAll<Diyarak.Market.Application.Photos.IListingPhotoRepository>();
                    services.AddSingleton<Diyarak.Market.Application.Photos.IListingPhotoRepository>(new EmptyListingPhotoRepository());
                    services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyRepository>();
                    services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyRepository>(new EmptyAgencyRepository());
                    services.RemoveAll<IMarketListingRepository>();
                    services.AddSingleton<IMarketListingRepository>(
                        ListingRepository);

                    services.RemoveAll<IMarketPropertyRepository>();
                    services.AddSingleton<IMarketPropertyRepository>(
                        PropertyRepository);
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
                    services.RemoveAll<IPublisherPhoneLookup>();
                    services.AddSingleton<IPublisherPhoneLookup>(new NullPhoneLookup());
                });
        }
    }

    public sealed class StubMarketListingRepository(
        MarketListing? listing)
        : IMarketListingRepository
    {
        public int FindCallCount { get; private set; }

        public Task<MarketListing?> FindByIdAsync(
            Guid listingId,
            CancellationToken cancellationToken = default)
        {
            FindCallCount++;

            return Task.FromResult(
                listing?.Id == listingId
                    ? listing
                    : null);
        }

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(
            Guid publisherUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>(
                Array.Empty<MarketListing>());

        public Task AddAsync(
            MarketListing listing,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(
            MarketListing listing,
            long expectedVersion,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    public sealed class StubMarketPropertyRepository(
        MarketProperty? property)
        : IMarketPropertyRepository
    {
        public int FindCallCount { get; private set; }

        public Task<MarketProperty?> FindByIdAsync(
            Guid propertyId,
            CancellationToken cancellationToken = default)
        {
            FindCallCount++;

            return Task.FromResult(
                property?.Id == propertyId
                    ? property
                    : null);
        }

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketProperty>>(
                Array.Empty<MarketProperty>());

        public Task<IReadOnlyList<MarketProperty>> FindPageByOwnerUserIdAsync(
            Guid ownerUserId,
            int skip,
            int take,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketProperty>>(
                Array.Empty<MarketProperty>());

        public Task AddAsync(
            MarketProperty property,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(
            MarketProperty property,
            long expectedVersion,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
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
