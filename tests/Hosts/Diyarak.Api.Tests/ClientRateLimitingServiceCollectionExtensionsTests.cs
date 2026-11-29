using Xunit;
using Diyarak.Api.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Diyarak.Api.Tests;

public sealed class ClientRateLimitingServiceCollectionExtensionsTests
{
    [Fact]
    public void Registers_rate_limiter_with_defaults()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        IConfiguration config = new ConfigurationBuilder().Build();

        IServiceCollection result = services.AddClientRateLimiting(config);

        Assert.Same(services, result);
    }

    [Fact]
    public void Throws_when_permit_limit_is_zero()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["RateLimiting:PermitLimit"] = "0",
        });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddClientRateLimiting(config));
        Assert.Contains("PermitLimit", ex.Message);
        Assert.Contains("positive", ex.Message);
    }

    [Fact]
    public void Throws_when_permit_limit_is_negative()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["RateLimiting:PermitLimit"] = "-5",
        });

        Assert.Throws<InvalidOperationException>(() => services.AddClientRateLimiting(config));
    }

    [Fact]
    public void Throws_when_window_seconds_is_zero()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["RateLimiting:WindowSeconds"] = "0",
        });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddClientRateLimiting(config));
        Assert.Contains("WindowSeconds", ex.Message);
    }

    [Fact]
    public void Throws_when_otp_limits_are_non_positive()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["RateLimiting:Otp:PermitLimit"] = "0",
        });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddClientRateLimiting(config));
        Assert.Contains("Otp", ex.Message);
    }

    [Fact]
    public void Throws_when_contact_limits_are_non_positive()
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["RateLimiting:Contact:PermitLimit"] = "0",
        });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddClientRateLimiting(config));
        Assert.Contains("Contact", ex.Message);
    }

    [Fact]
    public void Accepts_custom_positive_limits()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        IConfiguration config = Build(new Dictionary<string, string?>
        {
            ["RateLimiting:PermitLimit"] = "200",
            ["RateLimiting:WindowSeconds"] = "120",
        });

        IServiceCollection result = services.AddClientRateLimiting(config);

        Assert.Same(services, result);
    }

    [Fact]
    public void Default_constants_are_sensible()
    {
        Assert.Equal(100, ClientRateLimitingServiceCollectionExtensions.DefaultPermitLimit);
        Assert.Equal(60, ClientRateLimitingServiceCollectionExtensions.DefaultWindowSeconds);
        Assert.Equal(10, ClientRateLimitingServiceCollectionExtensions.DefaultOtpPermitLimit);
        Assert.Equal(900, ClientRateLimitingServiceCollectionExtensions.DefaultOtpWindowSeconds);
        Assert.Equal(30, ClientRateLimitingServiceCollectionExtensions.DefaultContactPermitLimit);
        Assert.Equal(900, ClientRateLimitingServiceCollectionExtensions.DefaultContactWindowSeconds);
    }

    [Fact]
    public void Policy_names_are_defined()
    {
        Assert.Equal("otp", ClientRateLimitingServiceCollectionExtensions.OtpPolicy);
        Assert.Equal("contact", ClientRateLimitingServiceCollectionExtensions.ContactPolicy);
        Assert.Equal("report", ClientRateLimitingServiceCollectionExtensions.ReportPolicy);
        Assert.Equal("view", ClientRateLimitingServiceCollectionExtensions.ViewPolicy);
    }

    private static IConfiguration Build(Dictionary<string, string?> data) =>
        new ConfigurationBuilder().AddInMemoryCollection(data).Build();
}
