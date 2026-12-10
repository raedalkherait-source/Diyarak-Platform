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

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly StubPriceReportQuery _query = new();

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
        public List<AreaPriceReportEntry> Entries { get; } = [];

        public Task<IReadOnlyList<AreaPriceReportEntry>> GetGovernorateReportAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AreaPriceReportEntry>>(Entries);

        public Task<IReadOnlyList<AreaPriceReportEntry>> GetDistrictReportAsync(SyrianGovernorate governorate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AreaPriceReportEntry>>(Entries);
    }
}
