using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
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
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class BulkImportEndpointTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";
    private static readonly SymmetricSecurityKey SigningKey = new(Enumerable.Range(7, 32).Select(static v => (byte)v).ToArray());
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    private static MultipartFormDataContent CreateCsvContent(string csv)
    {
        var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(fileContent, "file", "import.csv");
        return content;
    }

    [Fact]
    public async Task Import_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        using var content = CreateCsvContent("category,city,headline,publishingRole,transactionIntent\nApartment,Damascus,Test,Owner,Sell");
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Import_without_agency_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        using var content = CreateCsvContent("category,city,headline,publishingRole,transactionIntent\nApartment,Damascus,Test,Owner,Sell");
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Import_valid_csv_returns_200()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        string csv = "category,city,headline,publishingRole,transactionIntent,isOnRequest,allowCalls\nApartment,Damascus,Nice flat,Owner,Sell,true,true";
        using var content = CreateCsvContent(csv);
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(1, body.RootElement.GetProperty("created").GetInt32());
        Assert.Equal(0, body.RootElement.GetProperty("failed").GetInt32());
    }

    [Fact]
    public async Task Import_invalid_row_reports_error()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        string csv = "category,city,headline,publishingRole,transactionIntent\nBadCategory,Damascus,Test,Owner,Sell";
        using var content = CreateCsvContent(csv);
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("created").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("failed").GetInt32());
        Assert.True(body.RootElement.GetProperty("errors").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Import_empty_csv_returns_400()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        using var content = CreateCsvContent("category,city,headline,publishingRole,transactionIntent");
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly InMemoryAgencyRepository _agencies = new();

        public Agency SeedAgency(Guid ownerUserId)
        {
            Agency agency = Agency.Create(Guid.NewGuid(), ownerUserId, "Test Agency", null, "Damascus", "Damascus");
            _agencies.Items[agency.Id] = agency;
            _agencies.ByOwner[ownerUserId] = agency;
            return agency;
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
                services.AddSingleton<IMarketListingRepository>(new StubListingRepository());
                services.RemoveAll<IMarketPropertyRepository>();
                services.AddSingleton<IMarketPropertyRepository>(new StubPropertyRepository());
                services.RemoveAll<IListingPhotoRepository>();
                services.AddSingleton<IListingPhotoRepository>(new EmptyListingPhotoRepository());
                services.RemoveAll<IAgencyRepository>();
                services.AddSingleton<IAgencyRepository>(_agencies);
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

    private sealed class StubListingRepository : IMarketListingRepository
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

    private sealed class StubPropertyRepository : IMarketPropertyRepository
    {
        public Task<MarketProperty?> FindByIdAsync(Guid propertyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<MarketProperty?>(null);

        public Task<IReadOnlyList<MarketProperty>> FindByOwnerUserIdAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketProperty>>([]);

        public Task AddAsync(MarketProperty property, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketProperty property, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class InMemoryAgencyRepository : IAgencyRepository
    {
        public Dictionary<Guid, Agency> Items { get; } = [];
        public Dictionary<Guid, Agency> ByOwner { get; } = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ByOwner.GetValueOrDefault(ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(new Dictionary<Guid, Agency>());

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default)
        {
            Items[agency.Id] = agency;
            ByOwner[agency.OwnerUserId] = agency;
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[agency.Id] = agency;
            return Task.FromResult(true);
        }
    }
}
