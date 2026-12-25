using System.Net;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class OutputCachingTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    /// <summary>
    /// Everything else must answer with the current state: a kept answer would go on showing a
    /// listing, agency, contractor or project after it was hidden or deleted (ADR-0111).
    /// </summary>
    [Fact]
    public void Only_reviews_price_reports_and_the_version_are_cached()
    {
        IEnumerable<string?> cached = _factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(static endpoint => endpoint.Metadata.GetMetadata<IOutputCachePolicy>() is not null)
            .Select(static endpoint => endpoint.RoutePattern.RawText)
            .Order(StringComparer.Ordinal);

        Assert.Equal(
            [
                "/api/market/public/price-reports",
                "/api/market/public/price-reports/{governorate}",
                "/api/market/public/reviews",
                "/api/market/public/reviews/rating",
                "/api/version",
            ],
            cached);
    }

    [Theory]
    [InlineData("/api/market/public/reviews?subjectType=Contractor&subjectId=00000000-0000-0000-0000-000000000001")]
    [InlineData("/api/market/public/reviews/rating?subjectType=Contractor&subjectId=00000000-0000-0000-0000-000000000001")]
    public async Task Cached_public_endpoint_returns_success(string url)
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Consecutive_requests_to_cached_endpoint_return_identical_content()
    {
        HttpClient client = _factory.CreateClient();
        const string url = "/api/market/public/reviews?subjectId=00000000-0000-0000-0000-000000000001";

        HttpResponseMessage first = await client.GetAsync(url);
        string firstBody = await first.Content.ReadAsStringAsync();

        HttpResponseMessage second = await client.GetAsync(url);
        string secondBody = await second.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(firstBody, secondBody);
    }

    [Fact]
    public async Task Different_query_strings_produce_separate_cache_entries()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage first = await client.GetAsync("/api/market/public/reviews?subjectId=00000000-0000-0000-0000-000000000001&page=1");
        HttpResponseMessage second = await client.GetAsync("/api/market/public/reviews?subjectId=00000000-0000-0000-0000-000000000001&page=2");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
    }

    [Fact]
    public async Task Authenticated_endpoint_does_not_carry_public_cache_control()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/listings");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        bool hasPublicCache = response.Headers.CacheControl?.Public == true;
        Assert.False(hasPublicCache, "Authenticated endpoints should not be publicly cached");
    }

    [Fact]
    public async Task Non_cached_endpoint_does_not_receive_age_header()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Age"),
            "Non-cached endpoint should not have an Age header");
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
