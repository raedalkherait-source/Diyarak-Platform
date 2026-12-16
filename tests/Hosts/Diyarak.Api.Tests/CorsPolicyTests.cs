using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class CorsPolicyTests : IDisposable
{
    private const string AllowedOrigin = "https://diyarak.app";
    private const string DisallowedOrigin = "https://evil.example.com";

    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Preflight_with_allowed_origin_returns_cors_headers()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/version");
        request.Headers.Add("Origin", AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(AllowedOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Preflight_with_disallowed_origin_omits_cors_headers()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/version");
        request.Headers.Add("Origin", DisallowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Simple_get_with_allowed_origin_returns_allow_origin_header()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("Origin", AllowedOrigin);

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.Contains("Access-Control-Allow-Origin"));
        Assert.Equal(AllowedOrigin, response.Headers.GetValues("Access-Control-Allow-Origin").Single());
    }

    [Fact]
    public async Task Simple_get_with_disallowed_origin_omits_allow_origin_header()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/version");
        request.Headers.Add("Origin", DisallowedOrigin);

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task Preflight_allows_any_header()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/version");
        request.Headers.Add("Origin", AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "GET");
        request.Headers.Add("Access-Control-Request-Headers", "Authorization, Content-Type, X-Custom");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(response.Headers.Contains("Access-Control-Allow-Headers"));
    }

    [Fact]
    public async Task Preflight_allows_post_method()
    {
        HttpClient client = _factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/market/listings/search");
        request.Headers.Add("Origin", AllowedOrigin);
        request.Headers.Add("Access-Control-Request-Method", "POST");

        HttpResponseMessage response = await client.SendAsync(request);

        Assert.True(response.Headers.Contains("Access-Control-Allow-Methods"));
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration =>
                configuration.AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["Cors:AllowedOrigins:0"] = AllowedOrigin,
                    }));
            return base.CreateHost(builder);
        }
    }
}
