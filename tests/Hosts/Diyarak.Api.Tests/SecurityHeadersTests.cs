using System.Net;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class SecurityHeadersTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Theory]
    [InlineData("X-Content-Type-Options", "nosniff")]
    [InlineData("X-Frame-Options", "DENY")]
    [InlineData("Referrer-Policy", "no-referrer")]
    public async Task Api_response_includes_security_header(string header, string expected)
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains(header) || response.Content.Headers.Contains(header),
            $"Missing header: {header}");
        string value = response.Headers.Contains(header)
            ? response.Headers.GetValues(header).Single()
            : response.Content.Headers.GetValues(header).Single();
        Assert.Equal(expected, value);
    }

    [Fact]
    public async Task Api_response_includes_permissions_policy()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.True(response.Headers.Contains("Permissions-Policy"));
        string value = response.Headers.GetValues("Permissions-Policy").Single();
        Assert.Contains("camera=()", value);
        Assert.Contains("microphone=()", value);
        Assert.Contains("geolocation=()", value);
    }

    [Fact]
    public async Task Api_response_includes_content_security_policy()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.True(response.Headers.Contains("Content-Security-Policy"));
        string csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("default-src 'none'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
    }

    [Fact]
    public async Task Security_headers_present_on_error_responses()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/nonexistent-endpoint");

        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
        Assert.True(response.Headers.Contains("X-Frame-Options"));
        Assert.True(response.Headers.Contains("Content-Security-Policy"));
    }

    [Fact]
    public async Task Security_headers_present_on_post_requests()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.PostAsync("/api/market/listings/search", null);

        Assert.True(response.Headers.Contains("X-Content-Type-Options"));
        Assert.True(response.Headers.Contains("X-Frame-Options"));
        Assert.True(response.Headers.Contains("Referrer-Policy"));
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
