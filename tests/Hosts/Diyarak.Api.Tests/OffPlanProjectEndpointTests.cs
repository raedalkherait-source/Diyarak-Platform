using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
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

public sealed class OffPlanProjectEndpointTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";
    private static readonly SymmetricSecurityKey SigningKey = new(Enumerable.Range(7, 32).Select(static v => (byte)v).ToArray());
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task List_public_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/offplan");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(body.RootElement.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task Get_public_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/offplan/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_mine_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/offplan");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_mine_without_agency_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/offplan");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_without_agency_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/offplan",
            new { Name = "Test Project", Governorate = "Damascus", District = "Mezzeh", ConstructionStatus = 1, TotalUnits = 50 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_with_agency_returns_201()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/offplan",
            new { Name = "Test Project", Governorate = "Damascus", District = "Mezzeh", ConstructionStatus = 1, TotalUnits = 50 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Project", body.RootElement.GetProperty("name").GetString());
        Assert.False(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Toggle_publish_returns_200()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/market/offplan/{project.Id}/publish",
            new { ExpectedVersion = 1L, Publish = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.True(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Delete_unpublished_returns_204()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/offplan/{project.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_published_returns_409()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedPublishedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/offplan/{project.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/offplan/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_mine_after_create_returns_project()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        factory.SeedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/offplan");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(1, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Get_public_published_returns_200()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedPublishedProject(agency.Id);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/offplan/{project.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Project", body.RootElement.GetProperty("name").GetString());
        Assert.True(body.RootElement.TryGetProperty("agency", out _));
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly InMemoryAgencyRepository _agencies = new();
        private readonly InMemoryOffPlanProjectRepository _projects = new();

        public Agency SeedAgency(Guid ownerUserId)
        {
            Agency agency = Agency.Create(Guid.NewGuid(), ownerUserId, "Test Agency", null, "Damascus", "Damascus");
            _agencies.Items[agency.Id] = agency;
            _agencies.ByOwner[ownerUserId] = agency;
            return agency;
        }

        public OffPlanProject SeedProject(Guid agencyId)
        {
            var project = OffPlanProject.Create(
                Guid.NewGuid(), agencyId, "Test Project", null,
                "Damascus", "Mezzeh", ConstructionStatus.Planned,
                50, null, null, null, DateTimeOffset.UtcNow);
            _projects.Items[project.Id] = project;
            return project;
        }

        public OffPlanProject SeedPublishedProject(Guid agencyId)
        {
            OffPlanProject project = SeedProject(agencyId);
            project.Publish();
            return project;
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
                services.AddSingleton<IMarketListingRepository>(new EmptyListingRepository());
                services.RemoveAll<IMarketPropertyRepository>();
                services.AddSingleton<IMarketPropertyRepository>(new AnyProperty());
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
                services.RemoveAll<IOffPlanProjectRepository>();
                services.AddSingleton<IOffPlanProjectRepository>(_projects);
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

    private sealed class InMemoryAgencyRepository : IAgencyRepository
    {
        public Dictionary<Guid, Agency> Items { get; } = [];
        public Dictionary<Guid, Agency> ByOwner { get; } = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ByOwner.GetValueOrDefault(ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                Items.Values.Where(a => ownerUserIds.Contains(a.OwnerUserId)).ToDictionary(a => a.OwnerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                Items.Where(kvp => agencyIds.Contains(kvp.Key)).ToDictionary(kvp => kvp.Key, kvp => kvp.Value));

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

    private sealed class InMemoryOffPlanProjectRepository : IOffPlanProjectRepository
    {
        public Dictionary<Guid, OffPlanProject> Items { get; } = [];

        public Task<OffPlanProject?> FindByIdAsync(Guid projectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(projectId));

        public Task<IReadOnlyList<OffPlanProject>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OffPlanProject>>([.. Items.Values.Where(p => p.AgencyId == agencyId)]);

        public Task<IReadOnlyList<OffPlanProject>> ListPublishedAsync(int offset, int take, string? governorate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OffPlanProject>>([.. Items.Values.Where(p => p.IsPublished).Skip(offset).Take(take)]);

        public Task AddAsync(OffPlanProject project, CancellationToken cancellationToken = default)
        {
            Items[project.Id] = project;
            return Task.CompletedTask;
        }

        public Task<bool> TrySaveAsync(OffPlanProject project, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[project.Id] = project;
            return Task.FromResult(true);
        }

        public Task DeleteAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            Items.Remove(projectId);
            return Task.CompletedTask;
        }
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
