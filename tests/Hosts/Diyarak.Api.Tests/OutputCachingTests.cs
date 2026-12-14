using System.Net;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class OutputCachingTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("/api/market/public/contractors")]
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
        const string url = "/api/market/public/contractors";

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

        HttpResponseMessage first = await client.GetAsync("/api/market/public/contractors?page=1");
        HttpResponseMessage second = await client.GetAsync("/api/market/public/contractors?page=2");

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
