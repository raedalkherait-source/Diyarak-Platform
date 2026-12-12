using System.Net;
using System.Net.Http.Headers;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class MiddlewareTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Response_includes_correlation_id_header()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.True(response.Headers.Contains("X-Correlation-ID"));
        string correlationId = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.False(string.IsNullOrWhiteSpace(correlationId));
    }

    [Fact]
    public async Task Supplied_correlation_id_is_echoed_back()
    {
        HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("X-Correlation-ID", "test-corr-123");

        HttpResponseMessage response = await client.SendAsync(request);

        string correlationId = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.Equal("test-corr-123", correlationId);
    }

    [Fact]
    public async Task Oversized_correlation_id_is_replaced()
    {
        HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("X-Correlation-ID", new string('x', 65));

        HttpResponseMessage response = await client.SendAsync(request);

        string correlationId = response.Headers.GetValues("X-Correlation-ID").Single();
        Assert.NotEqual(new string('x', 65), correlationId);
    }

    [Fact]
    public async Task Security_headers_are_present()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.Equal("nosniff", GetSingleHeader(response, "X-Content-Type-Options"));
        Assert.Equal("DENY", GetSingleHeader(response, "X-Frame-Options"));
        Assert.Equal("no-referrer", GetSingleHeader(response, "Referrer-Policy"));
        Assert.Contains("camera=()", GetSingleHeader(response, "Permissions-Policy"));
    }

    [Fact]
    public async Task Content_security_policy_header_is_present()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        string csp = GetSingleHeader(response, "Content-Security-Policy");
        Assert.Contains("default-src 'none'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
    }

    [Fact]
    public async Task Server_header_is_absent()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/version");

        Assert.False(response.Headers.Contains("Server"));
    }

    [Fact]
    public async Task Unauthenticated_protected_endpoint_returns_401()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/agency");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Response_supports_compression()
    {
        var handler = _factory.Server.CreateHandler();
        using var client = new HttpClient(handler) { BaseAddress = _factory.Server.BaseAddress };
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("br"));
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(
            response.Content.Headers.ContentEncoding.Any(e =>
                e is "br" or "gzip"),
            "Expected br or gzip content encoding");
    }

    private static string GetSingleHeader(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values)
            ? values.Single()
            : throw new KeyNotFoundException($"Header '{name}' not found");

    private sealed class TestApiFactory : TestApiFactoryBase;
}
