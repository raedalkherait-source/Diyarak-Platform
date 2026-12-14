using System.Net;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ApiVersioningTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Query_string_api_version_1_0_is_accepted()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version?api-version=1.0");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Header_api_version_1_0_is_accepted()
    {
        HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("api-version", "1.0");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Default_version_is_assumed_when_none_specified()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Versioned_and_unversioned_requests_return_same_body()
    {
        HttpClient client = _factory.CreateClient();

        string withVersion = await client.GetStringAsync("/api/version?api-version=1.0");
        string withoutVersion = await client.GetStringAsync("/api/version");

        Assert.Equal(withVersion, withoutVersion);
    }

    [Fact]
    public async Task Api_version_accepted_on_public_endpoint()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/contractors?api-version=1.0");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
