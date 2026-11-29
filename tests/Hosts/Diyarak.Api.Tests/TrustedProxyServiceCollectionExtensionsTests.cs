using Xunit;
using Diyarak.Api.RateLimiting;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Diyarak.Api.Tests;

public sealed class TrustedProxyServiceCollectionExtensionsTests
{
    [Fact]
    public void Returns_false_when_no_proxies_or_networks_configured()
    {
        var services = new ServiceCollection();
        IConfiguration config = new ConfigurationBuilder().Build();

        bool result = services.AddTrustedProxies(config);

        Assert.False(result);
    }

    [Fact]
    public void Returns_true_and_configures_known_proxy()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownProxies:0"] = "10.0.0.1",
        });

        bool result = services.AddTrustedProxies(config);

        Assert.True(result);
        ForwardedHeadersOptions options = ResolveOptions(services);
        Assert.Contains(options.KnownProxies, ip => ip.ToString() == "10.0.0.1");
        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
        Assert.Equal(1, options.ForwardLimit);
    }

    [Fact]
    public void Returns_true_and_configures_known_network()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownNetworks:0"] = "172.16.0.0/12",
        });

        bool result = services.AddTrustedProxies(config);

        Assert.True(result);
        ForwardedHeadersOptions options = ResolveOptions(services);
        Assert.NotEmpty(options.KnownIPNetworks);
    }

    [Fact]
    public void Throws_on_invalid_ip_address()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownProxies:0"] = "not-an-ip",
        });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddTrustedProxies(config));
        Assert.Contains("not-an-ip", ex.Message);
    }

    [Fact]
    public void Throws_on_invalid_cidr_network()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownNetworks:0"] = "garbage",
        });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddTrustedProxies(config));
        Assert.Contains("garbage", ex.Message);
    }

    [Fact]
    public void Throws_on_zero_prefix_length_network()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownNetworks:0"] = "0.0.0.0/0",
        });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddTrustedProxies(config));
        Assert.Contains("must not trust every address", ex.Message);
    }

    [Fact]
    public void Clears_default_known_proxies_and_networks()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["ReverseProxy:KnownProxies:0"] = "192.168.1.1",
        });

        services.AddTrustedProxies(config);
        ForwardedHeadersOptions options = ResolveOptions(services);

        Assert.Single(options.KnownProxies);
        Assert.Empty(options.KnownIPNetworks);
    }

    private static IConfiguration Build(Dictionary<string, string?> data) =>
        new ConfigurationBuilder().AddInMemoryCollection(data).Build();

    private static ForwardedHeadersOptions ResolveOptions(IServiceCollection services) =>
        services.BuildServiceProvider().GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
}
