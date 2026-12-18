using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ContentNegotiationTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Health_endpoint_returns_json_content_type()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Accept_json_header_is_honoured()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Accept_wildcard_returns_response_with_content_type()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("*/*"));

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.NotNull(response.Content.Headers.ContentType);
    }

    [Fact]
    public async Task Nonexistent_route_returns_problem_json_content_type()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/nonexistent");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        string? mediaType = response.Content.Headers.ContentType?.MediaType;
        Assert.True(
            mediaType == "application/problem+json" || mediaType == "application/json",
            $"Expected JSON content type but got: {mediaType}");
    }

    [Fact]
    public async Task Response_body_charset_is_utf8()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/health");

        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
    }

    [Fact]
    public async Task Multiple_accept_types_with_quality_prefers_json()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/xml", 0.5));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json", 1.0));

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
