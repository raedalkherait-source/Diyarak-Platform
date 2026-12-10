using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Property;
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
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using MarketProperty = Diyarak.Market.Property.Property;

using MarketListing = Diyarak.Market.Listing.Listing;
namespace Diyarak.Api.Tests;

public sealed class CreatePropertyEndpointTests
{
    private const string Issuer = "https://idp.example.test/";
    private const string Audience = "diyarak-api";

    private static readonly string[] PropertyFeatures =
    [
        "FittedKitchen",
        "BalconyOrTerrace",
    ];

    private static readonly SymmetricSecurityKey SigningKey =
        new(
            Encoding.UTF8.GetBytes(
                "diyarak-api-tests-signing-key-32-bytes-minimum-2026"))
        {
            KeyId = "diyarak-api-tests",
        };

    [Fact]
    public async Task Route_is_not_mapped_when_authentication_is_disabled()
    {
        using var factory = new TestApiFactory(
            userId: null,
            authenticationEnabled: false);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendValidCreateAsync(client);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Null(factory.Repository.AddedProperty);
    }

    [Fact]
    public async Task Create_without_access_token_returns_401()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await SendValidCreateAsync(client);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(factory.Repository.AddedProperty);
    }

    [Fact]
    public async Task Create_with_valid_unmapped_identity_returns_403()
    {
        using var factory = new TestApiFactory(userId: null);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("unmapped-user"));

        HttpResponseMessage response = await SendValidCreateAsync(client);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Null(factory.Repository.AddedProperty);
    }

    [Fact]
    public async Task Create_with_invalid_request_returns_400()
    {
        using var factory = new TestApiFactory(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/market/properties",
            new
            {
                category = "UnknownCategory",
                address = new
                {
                    street = "Market Street",
                    houseNumber = "12A",
                    postalCode = "23552",
                    city = "Luebeck",
                },
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertProblemCodeAsync(
            response,
            CreatePropertyErrors.InvalidRequest.Code);
        Assert.Null(factory.Repository.AddedProperty);
    }

    [Fact]
    public async Task Create_with_mapped_user_returns_201_and_persists_actor_owned_property()
    {
        Guid actorUserId = Guid.NewGuid();
        using var factory = new TestApiFactory(actorUserId);
        using HttpClient client = factory.CreateClient();
        AddBearerToken(client, CreateToken("mapped-user"));

        HttpResponseMessage response = await SendValidCreateAsync(client);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        MarketProperty property = Assert.IsType<MarketProperty>(
            factory.Repository.AddedProperty);

        Assert.Equal(actorUserId, property.OwnerUserId);
        Assert.Equal(PropertyCategory.Apartment, property.Category);
        Assert.Equal("Market Street", property.Address.Street);
        Assert.Equal("12A", property.Address.HouseNumber);
        Assert.Equal("23552", property.Address.PostalCode);
        Assert.Equal("Luebeck", property.Address.City);
        Assert.Equal(53.8655, property.Address.Location?.Latitude);
        Assert.Equal(10.6866, property.Address.Location?.Longitude);
        Assert.Equal(82.5m, property.LivingArea?.Value);
        Assert.Equal(3.5m, property.TotalRooms);
        Assert.Equal(FurnishingQuality.Upscale, property.FurnishingQuality);
        Assert.Contains(
            PropertyFeature.BalconyOrTerrace,
            property.Features);

        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);
        Guid responsePropertyId =
            document.RootElement.GetProperty("propertyId").GetGuid();

        Assert.False(
            document.RootElement.TryGetProperty(
                "ownerUserId",
                out _));
        Assert.Equal(property.Id, responsePropertyId);
        Assert.Equal(
            $"/api/market/properties/{property.Id}",
            response.Headers.Location?.OriginalString);
    }

    private static Task<HttpResponseMessage> SendValidCreateAsync(
        HttpClient client)
    {
        return client.PostAsJsonAsync(
            "/api/market/properties",
            new
            {
                category = "Apartment",
                address = new
                {
                    street = "Market Street",
                    houseNumber = "12A",
                    postalCode = "23552",
                    city = "Luebeck",
                    location = new
                    {
                        latitude = 53.8655,
                        longitude = 10.6866,
                    },
                },
                livingArea = new
                {
                    value = 82.5m,
                    unit = "SquareMeter",
                },
                totalRooms = 3.5m,
                bedroomCount = 2,
                bathroomCount = 1,
                furnishingQuality = "Upscale",
                features = PropertyFeatures,
                constructionYear = 1998,
                lastModernizationYear = 2024,
                parkingSpaceCount = 1,
            });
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

    private static async Task AssertProblemCodeAsync(
        HttpResponseMessage response,
        string expectedCode)
    {
        string body = await response.Content.ReadAsStringAsync();
        using JsonDocument document = JsonDocument.Parse(body);

        Assert.Equal(
            expectedCode,
            document.RootElement.GetProperty("code").GetString());
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly Guid? _userId;
        private readonly bool _authenticationEnabled;

        public TestApiFactory(
            Guid? userId,
            bool authenticationEnabled = true)
        {
            _userId = userId;
            _authenticationEnabled = authenticationEnabled;
            Repository = new StubMarketPropertyRepository();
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

    public sealed class StubMarketPropertyRepository
        : IMarketPropertyRepository
    {
        public MarketProperty? AddedProperty { get; private set; }

        public Task<MarketProperty?> FindByIdAsync(
            Guid propertyId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<MarketProperty?>(null);

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(
            Guid ownerUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketProperty>>([]);

        public Task AddAsync(
            MarketProperty property,
            CancellationToken cancellationToken = default)
        {
            AddedProperty = property;
            return Task.CompletedTask;
        }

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
