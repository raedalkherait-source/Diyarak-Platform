using System.Net;
using System.Text.Json;
using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Property;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class PriceReportEndpointTests
{

    [Fact]
    public async Task Governorate_report_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/price-reports");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task District_report_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/price-reports/Damascus");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("entries").GetArrayLength());
    }

    [Fact]
    public async Task District_report_invalid_governorate_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/price-reports/InvalidPlace");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Governorate_report_returns_seeded_data()
    {
        using var factory = new TestApiFactory();
        factory.SeedReport("Damascus", "Sale", "Apartment", 10, 50000m, 30000m, 80000m, "USD");
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/price-reports");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(1, body.RootElement.GetProperty("entries").GetArrayLength());
        JsonElement entry = body.RootElement.GetProperty("entries")[0];
        Assert.Equal("Damascus", entry.GetProperty("area").GetString());
        Assert.Equal(10, entry.GetProperty("listingCount").GetInt32());
    }

    [Fact]
    public async Task Report_entries_carry_the_price_per_square_metre_when_known()
    {
        using var factory = new TestApiFactory();
        factory.Add(new AreaPriceReportEntry("Damascus", "Sell", "Apartment", 5, 100_000m, 308_000m, 50_000m, 1_000_000m, "USD", 1166.67m, 3, 1000m));
        factory.Add(new AreaPriceReportEntry("Aleppo", "Rent", "Apartment", 3, 400m, 400m, 300m, 500m, "USD", null, 2));
        using HttpClient client = factory.CreateClient();

        using JsonDocument body = JsonDocument.Parse(await client.GetStringAsync("/api/market/public/price-reports"));
        JsonElement known = body.RootElement.GetProperty("entries")[0];
        JsonElement unknown = body.RootElement.GetProperty("entries")[1];

        Assert.Equal(1166.67m, known.GetProperty("averagePricePerSquareMeter").GetDecimal());
        Assert.Equal(1000m, known.GetProperty("medianPricePerSquareMeter").GetDecimal());
        Assert.Equal((308_000m, 100_000m), (known.GetProperty("averagePrice").GetDecimal(), known.GetProperty("medianPrice").GetDecimal()));
        Assert.Equal(3, known.GetProperty("areaListingCount").GetInt32());
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("averagePricePerSquareMeter").ValueKind);
        Assert.Equal(JsonValueKind.Null, unknown.GetProperty("medianPricePerSquareMeter").ValueKind);
        Assert.Equal(2, unknown.GetProperty("areaListingCount").GetInt32());
    }

    [Fact]
    public async Task A_query_string_does_not_skip_the_report_cache()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        foreach (string path in new[] { "/api/market/public/price-reports", "/api/market/public/price-reports?a=1", "/api/market/public/price-reports?b=2" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);
        foreach (string path in new[] { "/api/market/public/price-reports/Homs?x=1", "/api/market/public/price-reports/Homs?x=2" })
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(path)).StatusCode);

        Assert.Equal((1, 1), (factory.GovernorateCalls, factory.DistrictCalls));
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly StubPriceReportQuery _query = new();

        public int GovernorateCalls => _query.GovernorateCalls;

        public int DistrictCalls => _query.DistrictCalls;

        public void Add(AreaPriceReportEntry entry) => _query.Entries.Add(entry);

        public void SeedReport(string area, string intent, string category, int count, decimal avg, decimal min, decimal max, string currency)
        {
            _query.Entries.Add(new AreaPriceReportEntry(area, intent, category, count, avg, avg, min, max, currency));
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAreaPriceReportQuery>();
            services.AddSingleton<IAreaPriceReportQuery>(_query);
        }
    }

    private sealed class StubPriceReportQuery : IAreaPriceReportQuery
    {
        private int _governorateCalls;
        private int _districtCalls;

        public List<AreaPriceReportEntry> Entries { get; } = [];

        public int GovernorateCalls => Volatile.Read(ref _governorateCalls);

        public int DistrictCalls => Volatile.Read(ref _districtCalls);

        public Task<IReadOnlyList<AreaPriceReportEntry>> GetGovernorateReportAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _governorateCalls);
            return Task.FromResult<IReadOnlyList<AreaPriceReportEntry>>(Entries);
        }

        public Task<IReadOnlyList<AreaPriceReportEntry>> GetDistrictReportAsync(SyrianGovernorate governorate, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref _districtCalls);
            return Task.FromResult<IReadOnlyList<AreaPriceReportEntry>>(Entries);
        }
    }
}
