using Diyarak.Api.Authentication;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class OidcAuthenticationOptionsTests
{
    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static Dictionary<string, string?> ValidConfig() => new()
    {
        ["Authentication:Enabled"] = "true",
        ["Authentication:Issuer"] = "https://auth.diyarak.app",
        ["Authentication:Audience"] = "https://api.diyarak.app",
    };

    [Fact]
    public void Load_returns_disabled_when_not_enabled()
    {
        OidcAuthenticationOptions options = OidcAuthenticationOptions.Load(
            Config(new Dictionary<string, string?> { ["Authentication:Enabled"] = "false" }));
        Assert.False(options.Enabled);
    }

    [Fact]
    public void Load_succeeds_with_valid_config()
    {
        OidcAuthenticationOptions options = OidcAuthenticationOptions.Load(Config(ValidConfig()));
        Assert.True(options.Enabled);
        Assert.Equal("https://auth.diyarak.app", options.Issuer);
        Assert.Equal("https://api.diyarak.app", options.Audience);
    }

    [Fact]
    public void Load_rejects_empty_issuer()
    {
        var values = ValidConfig();
        values["Authentication:Issuer"] = "";
        Assert.Throws<InvalidOperationException>(() =>
            OidcAuthenticationOptions.Load(Config(values)));
    }

    [Fact]
    public void Load_rejects_non_absolute_issuer()
    {
        var values = ValidConfig();
        values["Authentication:Issuer"] = "not-a-url";
        Assert.Throws<InvalidOperationException>(() =>
            OidcAuthenticationOptions.Load(Config(values)));
    }

    [Fact]
    public void Load_rejects_wildcard_issuer()
    {
        var values = ValidConfig();
        values["Authentication:Issuer"] = "https://auth.*.app";
        Assert.Throws<InvalidOperationException>(() =>
            OidcAuthenticationOptions.Load(Config(values)));
    }

    [Fact]
    public void Load_rejects_http_issuer_when_https_required()
    {
        var values = ValidConfig();
        values["Authentication:Issuer"] = "http://auth.diyarak.app";
        Assert.Throws<InvalidOperationException>(() =>
            OidcAuthenticationOptions.Load(Config(values)));
    }

    [Fact]
    public void Load_accepts_http_issuer_when_https_not_required()
    {
        var values = ValidConfig();
        values["Authentication:Issuer"] = "http://auth.diyarak.app";
        values["Authentication:RequireHttpsMetadata"] = "false";
        OidcAuthenticationOptions options = OidcAuthenticationOptions.Load(Config(values));
        Assert.Equal("http://auth.diyarak.app", options.Issuer);
    }

    [Fact]
    public void Load_rejects_empty_audience()
    {
        var values = ValidConfig();
        values["Authentication:Audience"] = "";
        Assert.Throws<InvalidOperationException>(() =>
            OidcAuthenticationOptions.Load(Config(values)));
    }

    [Fact]
    public void Load_rejects_wildcard_audience()
    {
        var values = ValidConfig();
        values["Authentication:Audience"] = "*";
        Assert.Throws<InvalidOperationException>(() =>
            OidcAuthenticationOptions.Load(Config(values)));
    }
}
