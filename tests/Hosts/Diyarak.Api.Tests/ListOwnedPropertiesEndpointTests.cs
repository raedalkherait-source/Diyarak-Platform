using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Xunit;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Identity.Application;
using MarketProperty = Diyarak.Market.Property.Property;

using MarketListing = Diyarak.Market.Listing.Listing;
namespace Diyarak.Api.Tests;

public sealed class ListOwnedPropertiesEndpointTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";

    private static readonly SymmetricSecurityKey SigningKey =
        new(
            Encoding.UTF8.GetBytes(
                "diyarak-api-tests-signing-key-which-is-long-enough-123456"))
        {
            KeyId = "diyarak-api-tests",
        };

    private static readonly PropertyFeature[] ExistingFeatures =
    [
        PropertyFeature.FittedKitchen,
        PropertyFeature.BalconyOrTerrace,
    ];

    [Fact]
    public async Task Route_is_not_mapped_when_authentication_is_disabled()
    {
        using var factory = new TestApiFactory(
            userId: null,
            properties: [],
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response =
            await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, factory.Repository.FindByOwnerCallCount);
    }

    [Fact]
    public async Task List_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(
            userId: null,
            properties: []);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response =
            await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(0, factory.Repository.FindByOwnerCallCount);
    }

    [Fact]
    public async Task List_with_valid_unmapped_identity_returns_403()
    {
        using var factory = new TestApiFactory(
            userId: null,
            properties: []);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("unmapped-user"));

        HttpResponseMessage response =
            await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(0, factory.Repository.FindByOwnerCallCount);
    }

    [Fact]
    public async Task List_with_mapped_user_returns_empty_array_when_no_property_exists()
    {
        Guid actorUserId = Guid.NewGuid();
        using var factory = new TestApiFactory(
            actorUserId,
            properties: []);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.Repository.FindByOwnerCallCount);
        Assert.Equal(actorUserId, factory.Repository.LastOwnerUserId);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;
        Assert.Equal(0, root.GetProperty("items").GetArrayLength());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(20, root.GetProperty("pageSize").GetInt32());
        Assert.False(root.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task List_with_mapped_user_does_not_expose_other_or_legacy_unowned_properties()
    {
        Guid actorUserId = Guid.NewGuid();
        MarketProperty other = CreateProperty(Guid.NewGuid(), "Other Street");
        MarketProperty legacy = CreateProperty(null, "Legacy Street");
        using var factory = new TestApiFactory(
            actorUserId,
            [other, legacy]);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        Assert.Equal(
            0,
            document.RootElement
                .GetProperty("items")
                .GetArrayLength());
    }

    [Fact]
    public async Task List_with_invalid_pagination_returns_400()
    {
        Guid actorUserId = Guid.NewGuid();
        using var factory = new TestApiFactory(actorUserId, properties: []);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync("/api/market/properties?page=1&pageSize=101");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        Assert.Equal(
            ListOwnedPropertiesErrors.InvalidPagination.Code,
            document.RootElement.GetProperty("code").GetString());
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(0, factory.Repository.FindByOwnerCallCount);
    }

    [Fact]
    public async Task List_first_page_with_more_results_exposes_next_link()
    {
        Guid actorUserId = Guid.NewGuid();
        MarketProperty first = CreateProperty(actorUserId, "First Street");
        MarketProperty second = CreateProperty(actorUserId, "Second Street");
        using var factory = new TestApiFactory(
            actorUserId,
            [first, second]);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync(
                "/api/market/properties?page=1&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "</api/market/properties?page=2&pageSize=1>; rel=\"next\"",
            response.Headers.GetValues("Link").Single());
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task List_middle_page_exposes_prev_and_next_links()
    {
        Guid actorUserId = Guid.NewGuid();
        MarketProperty first = CreateProperty(actorUserId, "First Street");
        MarketProperty second = CreateProperty(actorUserId, "Second Street");
        MarketProperty third = CreateProperty(actorUserId, "Third Street");
        using var factory = new TestApiFactory(
            actorUserId,
            [first, second, third]);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync(
                "/api/market/properties?page=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "</api/market/properties?page=1&pageSize=1>; rel=\"prev\", " +
            "</api/market/properties?page=3&pageSize=1>; rel=\"next\"",
            response.Headers.GetValues("Link").Single());
    }

    [Fact]
    public async Task List_last_page_exposes_prev_link_only()
    {
        Guid actorUserId = Guid.NewGuid();
        MarketProperty first = CreateProperty(actorUserId, "First Street");
        MarketProperty second = CreateProperty(actorUserId, "Second Street");
        using var factory = new TestApiFactory(
            actorUserId,
            [first, second]);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync(
                "/api/market/properties?page=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            "</api/market/properties?page=1&pageSize=1>; rel=\"prev\"",
            response.Headers.GetValues("Link").Single());
    }

    [Fact]
    public async Task List_with_mapped_owner_returns_management_representation()
    {
        Guid actorUserId = Guid.NewGuid();
        MarketProperty owned = CreateProperty(actorUserId, "Market Street");
        MarketProperty other = CreateProperty(Guid.NewGuid(), "Other Street");
        MarketProperty legacy = CreateProperty(null, "Legacy Street");
        using var factory = new TestApiFactory(
            actorUserId,
            [owned, other, legacy]);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response =
            await client.GetAsync("/api/market/properties");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Link"));
        Assert.Equal(1, factory.Repository.FindByOwnerCallCount);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement root = document.RootElement;
        Assert.Equal(1, root.GetProperty("items").GetArrayLength());
        Assert.Equal(1, root.GetProperty("page").GetInt32());
        Assert.Equal(20, root.GetProperty("pageSize").GetInt32());
        Assert.False(root.GetProperty("hasMore").GetBoolean());

        JsonElement item = root.GetProperty("items")[0];
        Assert.Equal(
            owned.Id,
            item.GetProperty("propertyId").GetGuid());
        Assert.False(item.TryGetProperty("ownerUserId", out _));
        Assert.Equal(
            "Apartment",
            item.GetProperty("category").GetString());
        Assert.Equal(
            "Market Street",
            item.GetProperty("address")
                .GetProperty("street")
                .GetString());
        Assert.Equal(
            82.5m,
            item.GetProperty("livingArea")
                .GetProperty("value")
                .GetDecimal());
        Assert.Contains(
            item.GetProperty("features").EnumerateArray(),
            feature => feature.GetString() == "BalconyOrTerrace");
    }

    private static MarketProperty CreateProperty(
        Guid? ownerUserId,
        string street)
    {
        return new MarketProperty(
            Guid.NewGuid(),
            PropertyCategory.Apartment,
            new PropertyAddress(
                street,
                "12A",
                "23552",
                "Luebeck",
                new GeoCoordinate(53.8655, 10.6866)),
            livingArea: new Area(82.5m, AreaUnit.SquareMeter),
            usableArea: new Area(91m, AreaUnit.SquareMeter),
            totalRooms: 3.5m,
            bedroomCount: 2,
            bathroomCount: 1,
            furnishingQuality: FurnishingQuality.Upscale,
            features: ExistingFeatures,
            constructionYear: 1998,
            lastModernizationYear: 2024,
            parkingSpaceCount: 1,
            ownerUserId: ownerUserId);
    }

    private static void AddBearerToken(
        HttpClient client,
        string token)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                JwtBearerDefaults.AuthenticationScheme,
                token);
    }

    private static string CreateToken(string subject)
    {
        DateTime now = DateTime.UtcNow;
        var credentials = new SigningCredentials(
            SigningKey,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: Issuer,
            audience: Audience,
            claims:
            [
                new Claim("sub", subject),
            ],
            notBefore: now.AddMinutes(-10),
            expires: now.AddMinutes(5),
            signingCredentials: credentials);

        token.Header["typ"] = "at+jwt";

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly Guid? _userId;
        private readonly bool _authenticationEnabled;

        public TestApiFactory(
            Guid? userId,
            IReadOnlyList<MarketProperty> properties,
            bool authenticationEnabled = true)
        {
            _userId = userId;
            _authenticationEnabled = authenticationEnabled;
            Repository = new StubMarketPropertyRepository(properties);
        }

        public StubMarketPropertyRepository Repository { get; }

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
                            ["Authentication:Issuer"] = Issuer,
                            ["Authentication:Audience"] = Audience,
                            ["Authentication:RequireHttpsMetadata"] = "true",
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
                    services.RemoveAll<IExternalIdentityResolver>();
                    services.AddSingleton<IExternalIdentityResolver>(
                        new StubExternalIdentityResolver(_userId));

                    services.RemoveAll<IMarketPropertyRepository>();
                    services.AddSingleton<IMarketPropertyRepository>(
                        Repository);
                    services.RemoveAll<IMarketListingRepository>();
                    services.AddSingleton<IMarketListingRepository>(new EmptyListingRepository());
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

                    services.PostConfigure<JwtBearerOptions>(
                        JwtBearerDefaults.AuthenticationScheme,
                        options =>
                        {
                            var configuration =
                                new OpenIdConnectConfiguration
                                {
                                    Issuer = Issuer,
                                };

                            configuration.SigningKeys.Add(SigningKey);
                            options.Configuration = configuration;
                            options.ConfigurationManager =
                                new StaticConfigurationManager<
                                    OpenIdConnectConfiguration>(
                                    configuration);
                        });
                });
        }
    }

    private sealed class StubExternalIdentityResolver(Guid? userId)
        : IExternalIdentityResolver
    {
        public Task<Guid?> ResolveUserIdAsync(
            ExternalIdentity identity,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(userId);
    }

    public sealed class StubMarketPropertyRepository(
        IReadOnlyList<MarketProperty> properties)
        : IMarketPropertyRepository
    {
        public int FindByOwnerCallCount { get; private set; }

        public Guid? LastOwnerUserId { get; private set; }

        public Task<MarketProperty?> FindByIdAsync(
            Guid propertyId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<MarketProperty?>(null);

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default)
        {
            FindByOwnerCallCount++;
            LastOwnerUserId = ownerUserId;

            IReadOnlyList<MarketProperty> owned = properties
                .Where(property => property.OwnerUserId == ownerUserId)
                .ToArray();

            return Task.FromResult(owned);
        }

        public Task AddAsync(
            MarketProperty property,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(
            MarketProperty property,
            long expectedVersion,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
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
