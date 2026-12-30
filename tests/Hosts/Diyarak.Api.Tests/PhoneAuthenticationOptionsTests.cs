using Diyarak.Api.Authentication.Phone;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class PhoneAuthenticationOptionsTests
{
    private static readonly string ValidKey = Convert.ToBase64String(new byte[32]);

    private static IConfiguration Config(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static FakeHostEnvironment DevEnv() =>
        new() { EnvironmentName = "Development" };

    private static FakeHostEnvironment ProdEnv() =>
        new() { EnvironmentName = "Production" };

    private static Dictionary<string, string?> ValidConfig(string sender = "DevelopmentLog") => new()
    {
        ["Authentication:Phone:Enabled"] = "true",
        ["Authentication:Phone:Issuer"] = "https://auth.diyarak.app",
        ["Authentication:Phone:Audience"] = "https://api.diyarak.app",
        ["Authentication:Phone:SigningKey"] = ValidKey,
        ["Authentication:Phone:AccessTokenLifetimeMinutes"] = "60",
        ["Authentication:Phone:OtpSender"] = sender,
    };

    [Fact]
    public void Load_returns_disabled_when_not_enabled()
    {
        var config = Config(new Dictionary<string, string?> { ["Authentication:Phone:Enabled"] = "false" });
        PhoneAuthenticationOptions options = PhoneAuthenticationOptions.Load(config, DevEnv());
        Assert.False(options.Enabled);
    }

    [Fact]
    public void Load_succeeds_with_valid_config()
    {
        PhoneAuthenticationOptions options = PhoneAuthenticationOptions.Load(Config(ValidConfig()), DevEnv());
        Assert.True(options.Enabled);
        Assert.Equal("https://auth.diyarak.app", options.Issuer);
        Assert.Equal("https://api.diyarak.app", options.Audience);
    }

    [Fact]
    public void Codes_for_new_numbers_are_limited_by_day_too()
    {
        Dictionary<string, string?> values = ValidConfig();
        Assert.Equal(300, PhoneAuthenticationOptions.Load(Config(values), DevEnv()).UnusedNewNumberCodesPerDay);

        values["Authentication:Phone:UnusedNewNumberCodesPerDay"] = "900";
        Assert.Equal(900, PhoneAuthenticationOptions.Load(Config(values), DevEnv()).UnusedNewNumberCodesPerDay);

        values["Authentication:Phone:UnusedNewNumberCodesPerDay"] = "0";
        Assert.Throws<InvalidOperationException>(() => PhoneAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Codes_for_new_numbers_are_limited_and_the_limit_can_be_set()
    {
        Dictionary<string, string?> values = ValidConfig();
        Assert.Equal(100, PhoneAuthenticationOptions.Load(Config(values), DevEnv()).UnusedNewNumberCodesPerHour);

        values["Authentication:Phone:UnusedNewNumberCodesPerHour"] = "500";
        Assert.Equal(500, PhoneAuthenticationOptions.Load(Config(values), DevEnv()).UnusedNewNumberCodesPerHour);

        values["Authentication:Phone:UnusedNewNumberCodesPerHour"] = "0";
        Assert.Throws<InvalidOperationException>(() => PhoneAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("*")]
    [InlineData("https://auth.*.app")]
    public void Load_rejects_invalid_issuer(string issuer)
    {
        var values = ValidConfig();
        values["Authentication:Phone:Issuer"] = issuer;
        Assert.Throws<InvalidOperationException>(() =>
            PhoneAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_wildcard_audience()
    {
        var values = ValidConfig();
        values["Authentication:Phone:Audience"] = "*";
        Assert.Throws<InvalidOperationException>(() =>
            PhoneAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_non_base64_signing_key()
    {
        var values = ValidConfig();
        values["Authentication:Phone:SigningKey"] = "not-base64!!!";
        Assert.Throws<InvalidOperationException>(() =>
            PhoneAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_short_signing_key()
    {
        var values = ValidConfig();
        values["Authentication:Phone:SigningKey"] = Convert.ToBase64String(new byte[16]);
        Assert.Throws<InvalidOperationException>(() =>
            PhoneAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Theory]
    [InlineData("4")]
    [InlineData("1441")]
    public void Load_rejects_invalid_lifetime(string minutes)
    {
        var values = ValidConfig();
        values["Authentication:Phone:AccessTokenLifetimeMinutes"] = minutes;
        Assert.Throws<InvalidOperationException>(() =>
            PhoneAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_dev_log_sender_in_production()
    {
        Assert.Throws<InvalidOperationException>(() =>
            PhoneAuthenticationOptions.Load(Config(ValidConfig("DevelopmentLog")), ProdEnv()));
    }

    [Fact]
    public void Load_accepts_http_gateway_in_production()
    {
        PhoneAuthenticationOptions options =
            PhoneAuthenticationOptions.Load(Config(ValidConfig("HttpGateway")), ProdEnv());
        Assert.Equal("HttpGateway", options.OtpSender);
    }

    [Fact]
    public void MinimumSigningKeyBytes_is_32()
    {
        Assert.Equal(32, PhoneAuthenticationOptions.MinimumSigningKeyBytes);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
