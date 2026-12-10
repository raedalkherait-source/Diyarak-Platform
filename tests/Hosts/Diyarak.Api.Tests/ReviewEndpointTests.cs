using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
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

namespace Diyarak.Api.Tests;

public sealed class ReviewEndpointTests
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";
    private static readonly SymmetricSecurityKey SigningKey = new(Enumerable.Range(7, 32).Select(static v => (byte)v).ToArray());
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task List_reviews_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/reviews?subjectId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Get_rating_returns_zero_for_no_reviews()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/reviews/rating?subjectId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Create_review_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = Guid.NewGuid(), SubjectType = "Contractor", Rating = 4, Comment = "Good" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_review_for_non_existing_subject_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = Guid.NewGuid(), SubjectType = "Contractor", Rating = 4, Comment = "Good work" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_review_with_invalid_subject_type_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = Guid.NewGuid(), SubjectType = "Invalid", Rating = 4, Comment = "Test" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_review_for_contractor_returns_201()
    {
        using var factory = new TestApiFactory();
        Guid ownerId = Guid.NewGuid();
        Contractor contractor = factory.AddPublishedContractor(ownerId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 5, Comment = "Excellent" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(5, body.RootElement.GetProperty("rating").GetInt32());
    }

    [Fact]
    public async Task Create_duplicate_review_returns_409()
    {
        using var factory = new TestApiFactory();
        Guid ownerId = Guid.NewGuid();
        Contractor contractor = factory.AddPublishedContractor(ownerId);
        using HttpClient client = factory.ClientFor(UserId);

        await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 5, Comment = "First" });
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 3, Comment = "Second" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_review_returns_204()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.AddPublishedContractor(Guid.NewGuid());
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage createResponse = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 4, Comment = "Delete me" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Guid reviewId = created.RootElement.GetProperty("id").GetGuid();

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/reviews/{reviewId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_non_existing_review_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/reviews/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cannot_review_own_contractor_profile()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.AddPublishedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 5, Comment = "Self review" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class TestApiFactory : WebApplicationFactory<Program>
    {
        private readonly InMemoryContractorRepository _contractors = new();
        private readonly InMemoryReviewRepository _reviews = new();

        public Contractor AddPublishedContractor(Guid ownerUserId)
        {
            var contractor = Contractor.Create(
                Guid.NewGuid(), ownerUserId, "Test Contractor", null,
                "Damascus", null, ContractorSpecialty.GeneralConstruction,
                "+963912345678", DateTimeOffset.UtcNow);
            contractor.Publish();
            _contractors.Items[contractor.Id] = contractor;
            return contractor;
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
                services.AddSingleton<IAgencyRepository>(new EmptyAgencyRepository());
                services.RemoveAll<IAgencyPackageRepository>();
                services.AddSingleton<IAgencyPackageRepository>(new EmptyPackageRepository());
                services.RemoveAll<IActiveListingCounter>();
                services.AddSingleton<IActiveListingCounter>(new ZeroActiveListingCounter());
                services.RemoveAll<IContractorRepository>();
                services.AddSingleton<IContractorRepository>(_contractors);
                services.RemoveAll<IReviewRepository>();
                services.AddSingleton<IReviewRepository>(_reviews);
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

    private sealed class InMemoryContractorRepository : IContractorRepository
    {
        public Dictionary<Guid, Contractor> Items { get; } = [];

        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(id));

        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Values.FirstOrDefault(c => c.OwnerUserId == ownerUserId));

        public Task<IReadOnlyList<Contractor>> ListPublishedAsync(int offset, int take, string? governorate, ContractorSpecialty? specialty, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Contractor>>([.. Items.Values.Where(c => c.IsPublished).Skip(offset).Take(take)]);

        public Task AddAsync(Contractor contractor, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.CompletedTask;
        }

        public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.FromResult(true);
        }

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Items.Remove(id);
            return Task.CompletedTask;
        }
    }

    private sealed class InMemoryReviewRepository : IReviewRepository
    {
        private readonly List<Review> _reviews = [];

        public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_reviews.FirstOrDefault(r => r.Id == id));

        public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_reviews.FirstOrDefault(r => r.AuthorUserId == authorUserId && r.SubjectId == subjectId));

        public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Review>>([.. _reviews.Where(r => r.SubjectId == subjectId).Skip(offset).Take(take)]);

        public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default)
        {
            var subjectReviews = _reviews.Where(r => r.SubjectId == subjectId).ToArray();
            if (subjectReviews.Length == 0)
                return Task.FromResult<(double, int)?>(null);
            return Task.FromResult<(double, int)?>((subjectReviews.Average(r => r.Rating), subjectReviews.Length));
        }

        public Task AddAsync(Review review, CancellationToken cancellationToken = default)
        {
            _reviews.Add(review);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            _reviews.RemoveAll(r => r.Id == id);
            return Task.CompletedTask;
        }
    }
}
