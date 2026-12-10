using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Listing;
using Diyarak.Platform.Storage.FileSystem;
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
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity.Application;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class ListingPhotoEndpointTests : IDisposable
{
    private const string Issuer = "https://issuer.example.test";
    private const string Audience = "diyarak-api";

    private static readonly SymmetricSecurityKey SigningKey =
        new(Enumerable.Range(50, 32).Select(static value => (byte)value).ToArray());

    private static readonly Guid Owner = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Stranger = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    private readonly string _storageRoot =
        Path.Combine(Path.GetTempPath(), "diyarak-photo-tests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_storageRoot))
            Directory.Delete(_storageRoot, recursive: true);
    }

    [Fact]
    public async Task Owner_uploads_lists_downloads_and_deletes_sanitized_photo()
    {
        using var factory = new TestApiFactory(_storageRoot);
        MarketListing listing = factory.AddListing(published: false);
        using HttpClient client = factory.CreateClientFor(Owner);

        HttpResponseMessage uploaded = await UploadAsync(client, listing.Id, Fixture("exif-gps.jpg"), "image/jpeg");

        Assert.Equal(HttpStatusCode.Created, uploaded.StatusCode);
        Assert.Equal("no-store", uploaded.Headers.CacheControl?.ToString());
        using JsonDocument created = JsonDocument.Parse(await uploaded.Content.ReadAsStringAsync());
        Guid photoId = created.RootElement.GetProperty("photoId").GetGuid();
        Assert.Equal(0, created.RootElement.GetProperty("position").GetInt32());
        Assert.Equal("image/jpeg", created.RootElement.GetProperty("contentType").GetString());
        Assert.Equal(
            $"/api/market/listings/{listing.Id}/photos/{photoId}/content",
            uploaded.Headers.Location?.ToString());

        HttpResponseMessage listed = await client.GetAsync($"/api/market/listings/{listing.Id}/photos");
        using JsonDocument collection = JsonDocument.Parse(await listed.Content.ReadAsStringAsync());
        Assert.Equal(photoId, Assert.Single(collection.RootElement.GetProperty("items").EnumerateArray()).GetProperty("photoId").GetGuid());

        HttpResponseMessage content = await client.GetAsync(uploaded.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, content.StatusCode);
        Assert.Equal("image/jpeg", content.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", content.Headers.CacheControl?.ToString());
        byte[] bytes = await content.Content.ReadAsByteArrayAsync();
        Assert.Equal(-1, bytes.AsSpan().IndexOf("DiyarakTestCam"u8));

        string storedFile = Path.Combine(_storageRoot, "listings", listing.Id.ToString("N"), $"{photoId:N}.jpg");
        Assert.True(File.Exists(storedFile));

        HttpResponseMessage deleted = await client.DeleteAsync($"/api/market/listings/{listing.Id}/photos/{photoId}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.False(File.Exists(storedFile));
        Assert.Empty(factory.Photos.Photos);
    }

    [Fact]
    public async Task Upload_rejects_unsupported_and_oversized_content()
    {
        using var factory = new TestApiFactory(_storageRoot);
        MarketListing listing = factory.AddListing(published: false);
        using HttpClient client = factory.CreateClientFor(Owner);

        HttpResponseMessage svg = await UploadAsync(client, listing.Id, "<svg/>"u8.ToArray(), "image/svg+xml");
        Assert.Equal(HttpStatusCode.UnsupportedMediaType, svg.StatusCode);
        await AssertProblemCodeAsync(svg, ListingPhotoErrors.UnsupportedFormat.Code);

        byte[] oversized = new byte[ListingPhoto.MaximumSizeBytes + 1];
        HttpResponseMessage large = await UploadAsync(client, listing.Id, oversized, "image/jpeg");
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, large.StatusCode);

        Assert.False(Directory.Exists(Path.Combine(_storageRoot, "listings")));
    }

    [Fact]
    public async Task Non_owner_and_closed_listing_cannot_upload()
    {
        using var factory = new TestApiFactory(_storageRoot);
        MarketListing draft = factory.AddListing(published: false);
        MarketListing published = factory.AddListing(published: true);

        using HttpClient stranger = factory.CreateClientFor(Stranger);
        HttpResponseMessage concealed = await UploadAsync(stranger, draft.Id, Fixture("text-exif.png"), "image/png");
        Assert.Equal(HttpStatusCode.NotFound, concealed.StatusCode);

        using HttpClient owner = factory.CreateClientFor(Owner);
        Assert.Equal(
            HttpStatusCode.Created,
            (await UploadAsync(owner, published.Id, Fixture("text-exif.png"), "image/png")).StatusCode);

        published.Close(ListingClosureReason.Sold);
        HttpResponseMessage locked = await UploadAsync(owner, published.Id, Fixture("text-exif.png"), "image/png");
        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        await AssertProblemCodeAsync(locked, ListingPhotoErrors.ListingNotEditable.Code);
    }

    [Fact]
    public async Task Public_photo_is_hidden_until_published_then_cacheable_forever()
    {
        using var factory = new TestApiFactory(_storageRoot);
        MarketListing listing = factory.AddListing(published: false);
        using HttpClient owner = factory.CreateClientFor(Owner);

        HttpResponseMessage uploaded = await UploadAsync(owner, listing.Id, Fixture("exif-xmp.webp"), "image/webp");
        using JsonDocument created = JsonDocument.Parse(await uploaded.Content.ReadAsStringAsync());
        Guid photoId = created.RootElement.GetProperty("photoId").GetGuid();
        string publicUrl = $"/api/market/public/listings/{listing.Id}/photos/{photoId}";

        using HttpClient anonymous = factory.CreateClient();

        HttpResponseMessage hidden = await anonymous.GetAsync(publicUrl);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal("no-store", hidden.Headers.CacheControl?.ToString());

        listing.Publish();

        HttpResponseMessage visible = await anonymous.GetAsync(publicUrl);
        Assert.Equal(HttpStatusCode.OK, visible.StatusCode);
        Assert.Equal("image/webp", visible.Content.Headers.ContentType?.MediaType);
        Assert.Equal("public, max-age=31536000, immutable", visible.Headers.CacheControl?.ToString());
        Assert.Equal($"\"{photoId:N}\"", visible.Headers.ETag?.Tag);
        Assert.Equal(-1, (await visible.Content.ReadAsByteArrayAsync()).AsSpan().IndexOf("secret-xmp"u8));

        using var conditional = new HttpRequestMessage(HttpMethod.Get, publicUrl);
        conditional.Headers.IfNoneMatch.Add(new EntityTagHeaderValue($"\"{photoId:N}\""));
        HttpResponseMessage notModified = await anonymous.SendAsync(conditional);
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
        Assert.Empty(await notModified.Content.ReadAsByteArrayAsync());

        using var head = new HttpRequestMessage(HttpMethod.Head, publicUrl);
        HttpResponseMessage headResponse = await anonymous.SendAsync(head);
        Assert.Equal(HttpStatusCode.OK, headResponse.StatusCode);
        Assert.Empty(await headResponse.Content.ReadAsByteArrayAsync());

        HttpResponseMessage detail = await anonymous.GetAsync($"/api/market/public/listings/{listing.Id}");
        using JsonDocument detailJson = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        JsonElement photo = Assert.Single(detailJson.RootElement.GetProperty("photos").EnumerateArray());
        Assert.Equal(photoId, photo.GetProperty("photoId").GetGuid());
        Assert.Equal(publicUrl, photo.GetProperty("url").GetString());
    }

    private static Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid listingId, byte[] content, string contentType)
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return client.PostAsync($"/api/market/listings/{listingId}/photos", body);
    }

    private static byte[] Fixture(string name) =>
        File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    private static async Task AssertProblemCodeAsync(HttpResponseMessage response, string expectedCode)
    {
        using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expectedCode, document.RootElement.GetProperty("code").GetString());
    }

    private sealed class TestApiFactory(string storageRoot) : WebApplicationFactory<Program>
    {
        public InMemoryListingRepository Listings { get; } = new();

        public EmptyListingPhotoRepository Photos { get; } = new();

        public MarketListing AddListing(bool published)
        {
            var listing = new MarketListing(
                Guid.NewGuid(),
                Owner,
                new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Rent));
            listing.SetHeadline(new ListingHeadline("Apartment in Mezzeh"));
            listing.SetPrice(ListingPrice.OnRequest());

            if (published)
                listing.Publish();

            Listings.Items[listing.Id] = listing;
            return listing;
        }

        public HttpClient CreateClientFor(Guid userId)
        {
            HttpClient client = CreateClient();
            DateTime now = DateTime.UtcNow;
            string token = new JsonWebTokenHandler().CreateToken(
                new SecurityTokenDescriptor
                {
                    Issuer = Issuer,
                    Audience = Audience,
                    IssuedAt = now,
                    NotBefore = now,
                    Expires = now.AddMinutes(10),
                    TokenType = "at+jwt",
                    Subject = new ClaimsIdentity([new Claim("sub", userId.ToString("D"))]),
                    SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
                });
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(
                configuration => configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:Postgres"] =
                            "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                        ["Authentication:Enabled"] = "true",
                        ["Authentication:Issuer"] = Issuer,
                        ["Authentication:Audience"] = Audience,
                        ["Media:FileSystem:RootPath"] = storageRoot,
                    }));

            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureServices(
                services =>
                {
                    services.RemoveAll<IExternalIdentityResolver>();
                    services.AddSingleton<IExternalIdentityResolver>(new SubjectAsUserResolver());

                    services.RemoveAll<IMarketListingRepository>();
                    services.AddSingleton<IMarketListingRepository>(Listings);

                    services.RemoveAll<IMarketPropertyRepository>();
                    services.AddSingleton<IMarketPropertyRepository>(new AnyPropertyRepository());

                    services.RemoveAll<IListingPhotoRepository>();
                    services.AddSingleton<IListingPhotoRepository>(Photos);
                    services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyRepository>();
                    services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyRepository>(new EmptyAgencyRepository());

                    services.RemoveAll<IListingPhotoStorage>();
                    services.AddSingleton<IListingPhotoStorage>(new FileSystemListingPhotoStorage(storageRoot));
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
                            var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                            configuration.SigningKeys.Add(SigningKey);
                            options.Configuration = configuration;
                            options.ConfigurationManager =
                                new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
                        });
                });
        }
    }

    private sealed class SubjectAsUserResolver : IExternalIdentityResolver
    {
        public Task<Guid?> ResolveUserIdAsync(ExternalIdentity identity, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.TryParse(identity.Subject, out Guid userId) ? userId : (Guid?)null);
    }

    internal sealed class InMemoryListingRepository : IMarketListingRepository
    {
        public Dictionary<Guid, MarketListing> Items { get; } = [];

        public Task<MarketListing?> FindByIdAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(listingId));

        public Task<IReadOnlyList<MarketListing>> FindByPublisherUserIdAsync(Guid publisherUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<MarketListing>>([.. Items.Values.Where(item => item.PublisherUserId == publisherUserId)]);

        public Task AddAsync(MarketListing listing, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> TrySaveAsync(MarketListing listing, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class AnyPropertyRepository : IMarketPropertyRepository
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
        public List<ListingPhoto> Photos { get; } = [];

        public Task<IReadOnlyList<ListingPhoto>> ListByListingAsync(Guid listingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ListingPhoto>>([.. Photos.Where(p => p.ListingId == listingId)]);

        public Task<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>> ListByListingsAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>>>(new Dictionary<Guid, IReadOnlyList<ListingPhoto>>());

        public Task<ListingPhoto?> FindAsync(Guid listingId, Guid photoId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Photos.FirstOrDefault(p => p.ListingId == listingId && p.Id == photoId));

        public Task<bool> TryAddAsync(ListingPhoto photo, CancellationToken cancellationToken = default)
        {
            Photos.Add(photo);
            return Task.FromResult(true);
        }

        public Task DeleteAsync(ListingPhoto photo, CancellationToken cancellationToken = default)
        {
            Photos.Remove(photo);
            return Task.CompletedTask;
        }
    }
}
