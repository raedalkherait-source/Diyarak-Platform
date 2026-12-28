using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.BulkImport;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Api.Tests;

public sealed class BulkImportEndpointTests
{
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
    public async Task Import_names_the_rows_that_the_agency_already_has()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        const string csv = "category,city,headline,publishingRole,transactionIntent,isOnRequest\nApartment,Damascus,Other flat,Owner,Sell,true\nApartment,Damascus,Stored flat,Owner,Sell,true";
        using var content = CreateCsvContent(csv);
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, body.RootElement.GetProperty("created").GetInt32());
        Assert.Equal(3, Assert.Single(body.RootElement.GetProperty("repeated").EnumerateArray()).GetInt32());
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
        Assert.True(body.RootElement.GetProperty("problems").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Import_of_a_file_from_Arabic_Windows_reads_it_and_names_the_row()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        const string csv = "نوع العقار;المدينة;عنوان الإعلان;صفة المعلن;نوع العرض;السعر;العملة\r\nشقة;طرطوس;شقة للبيع;مكتب عقاري;للبيع;85,000;دولار\r\nقلعة;طرطوس;شقة للبيع;مكتب عقاري;للبيع;85,000;دولار";
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(CodePagesEncodingProvider.Instance.GetEncoding(1256)!.GetBytes(csv)), "file", "import.csv");
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, body.RootElement.GetProperty("created").GetInt32());
        JsonElement problem = Assert.Single(body.RootElement.GetProperty("problems").EnumerateArray());
        Assert.Equal(3, problem.GetProperty("row").GetInt32());
        Assert.Equal("category", problem.GetProperty("column").GetString());
        Assert.Equal("قلعة", problem.GetProperty("value").GetString());
    }

    [Theory]
    [InlineData("category,city\nApartment,Damascus", "market.import.missing_columns")]
    [InlineData("PK\u0003\u0004", "market.import.unreadable_file")]
    [InlineData("category,city,headline,publishingRole,transactionIntent\n\"Apartment", "market.import.unclosed_quote")]
    [InlineData(";;;", "market.import.invalid_request")]
    [InlineData("category,city,headline,publishingRole,transactionIntent\nApartment,Damascus,Nice flat,Owner,Sell", "market.import.not_an_agency")]
    public async Task Import_says_why_a_file_is_refused(string csv, string code)
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        using var content = CreateCsvContent(csv);
        HttpResponseMessage response = await client.PostAsync("/api/market/import/csv", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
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

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryAgencyRepository _agencies = new();

        public Agency SeedAgency(Guid ownerUserId)
        {
            Agency agency = Agency.Create(Guid.NewGuid(), ownerUserId, "Test Agency", null, "Damascus", "Damascus");
            _agencies.Items[agency.Id] = agency;
            _agencies.ByOwner[ownerUserId] = agency;
            return agency;
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IMarketListingRepository>();
            services.AddSingleton<IMarketListingRepository>(new StubListingRepository());
            services.RemoveAll<IMarketPropertyRepository>();
            services.AddSingleton<IMarketPropertyRepository>(new StubPropertyRepository());
            services.RemoveAll<IAgencyRepository>();
            services.AddSingleton<IAgencyRepository>(_agencies);
            services.RemoveAll<IImportedListingQuery>();
            services.AddSingleton<IImportedListingQuery>(new OneStoredListing());
        }
    }

    private sealed class OneStoredListing : IImportedListingQuery
    {
        public Task<IReadOnlyList<ImportedListing>> HoldAndListOpenAsync(Guid publisherUserId, IReadOnlyCollection<string> headlines, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ImportedListing>>(
                [new("Stored flat", PublishingRole.Owner, TransactionIntent.Sell, null, null, PropertyCategory.Apartment, null, "Damascus", null, null)]);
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
