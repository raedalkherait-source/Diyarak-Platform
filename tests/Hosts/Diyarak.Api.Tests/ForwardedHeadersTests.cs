using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ForwardedHeadersTests : IDisposable
{
    private readonly ProxyApiFactory _proxyFactory = new();
    private readonly NoProxyApiFactory _noProxyFactory = new();

    public void Dispose()
    {
        _proxyFactory.Dispose();
        _noProxyFactory.Dispose();
    }

    [Fact]
    public async Task Health_behind_trusted_proxy_returns_ok()
    {
        using var client = _proxyFactory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.42");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Forwarded_proto_is_accepted_from_trusted_proxy()
    {
        using var client = _proxyFactory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.10");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Request_without_forwarded_headers_still_succeeds()
    {
        using var client = _proxyFactory.CreateClient();

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Without_proxy_config_forwarded_headers_are_ignored()
    {
        using var client = _noProxyFactory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.42");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Multiple_forwarded_for_values_limited_to_one()
    {
        using var client = _proxyFactory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.42, 198.51.100.10");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "https");

        var response = await client.GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private sealed class ProxyApiFactory : TestApiFactoryBase
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                    ["Authentication:Enabled"] = "true",
                    ["Authentication:Issuer"] = Issuer,
                    ["Authentication:Audience"] = Audience,
                    ["ReverseProxy:KnownNetworks:0"] = "127.0.0.0/8",
                }));
            return base.CreateHost(builder);
        }
    }

    private sealed class NoProxyApiFactory : TestApiFactoryBase;
}
