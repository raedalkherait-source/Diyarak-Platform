using Diyarak.Api.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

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

    [Theory]
    [InlineData("RateLimiting:Photo:PermitLimit")]
    [InlineData("RateLimiting:Photo:WindowSeconds")]
    [InlineData("RateLimiting:Photo:UserPermitLimit")]
    public void Throws_when_photo_limits_are_non_positive(string key)
    {
        var services = new ServiceCollection();
        IConfiguration config = Build(new Dictionary<string, string?> { [key] = "0" });

        var ex = Assert.Throws<InvalidOperationException>(() => services.AddClientRateLimiting(config));
        Assert.Contains("Photo", ex.Message);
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
    public void Default_limits_leave_room_for_many_people_behind_one_address()
    {
        Assert.Equal(new ClientLimit(1000, 300, 60), ClientRateLimitingServiceCollectionExtensions.DefaultLimit);
        Assert.Equal(
            [
                ("contact", "Contact", new ClientLimit(150, 30, 900)),
                ("message", "Message", new ClientLimit(20, 10, 3600)),
                ("otp", "Otp", new ClientLimit(30, 30, 900)),
                ("otp-verify", "OtpVerify", new ClientLimit(90, 90, 900)),
                ("photo", "Photo", new ClientLimit(3000, 600, 60)),
                ("report", "Report", new ClientLimit(10, 10, 3600)),
                ("view", "View", new ClientLimit(600, 120, 3600)),
            ],
            ClientRateLimitingServiceCollectionExtensions.Policies
                .OrderBy(policy => policy.Key, StringComparer.Ordinal)
                .Select(policy => (policy.Key, policy.Value.Section, policy.Value.Default)));
    }

    [Theory]
    [InlineData("10.1.2.3", "10.1.2.4", false)]
    [InlineData("10.1.2.3", "::ffff:10.1.2.3", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff:1:2:3", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    public void One_ipv6_network_counts_as_one_address(string first, string second, bool same)
    {
        Assert.Equal(
            same,
            string.Equals(
                RateLimitClient.AddressKey(System.Net.IPAddress.Parse(first)),
                RateLimitClient.AddressKey(System.Net.IPAddress.Parse(second)),
                StringComparison.Ordinal));
    }

    [Fact]
    public void A_user_is_known_by_issuer_and_subject_once_authenticated()
    {
        static string? Key(string? authenticationType, string issuer, string subject) =>
            RateLimitClient.UserKey(new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                User = new(new System.Security.Claims.ClaimsIdentity(
                    [new("sub", subject, null, issuer)], authenticationType)),
            });

        Assert.NotNull(Key("test", "a", "1"));
        Assert.NotEqual(Key("test", "a", "1"), Key("test", "b", "1"));
        Assert.NotEqual(Key("test", "a", "1"), Key("test", "a", "2"));
        Assert.Null(Key(null, "a", "1"));
        Assert.Null(Key("test", "a", ""));
    }

    [Fact]
    public void Policy_names_are_defined()
    {
        Assert.Equal("otp", ClientRateLimitingServiceCollectionExtensions.OtpPolicy);
        Assert.Equal("otp-verify", ClientRateLimitingServiceCollectionExtensions.OtpVerifyPolicy);
        Assert.Equal("contact", ClientRateLimitingServiceCollectionExtensions.ContactPolicy);
        Assert.Equal("report", ClientRateLimitingServiceCollectionExtensions.ReportPolicy);
        Assert.Equal("view", ClientRateLimitingServiceCollectionExtensions.ViewPolicy);
        Assert.Equal("photo", ClientRateLimitingServiceCollectionExtensions.PhotoPolicy);
    }

    private static IConfiguration Build(Dictionary<string, string?> data) =>
        new ConfigurationBuilder().AddInMemoryCollection(data).Build();
}
