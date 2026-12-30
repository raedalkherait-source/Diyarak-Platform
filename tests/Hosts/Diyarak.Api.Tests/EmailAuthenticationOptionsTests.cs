using Diyarak.Api.Authentication.Email;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class EmailAuthenticationOptionsTests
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
        ["Authentication:Email:Enabled"] = "true",
        ["Authentication:Email:Issuer"] = "https://auth.diyarak.app",
        ["Authentication:Email:Audience"] = "https://api.diyarak.app",
        ["Authentication:Email:SigningKey"] = ValidKey,
        ["Authentication:Email:AccessTokenLifetimeMinutes"] = "60",
        ["Authentication:Email:OtpSender"] = sender,
    };

    [Fact]
    public void Load_returns_disabled_when_not_enabled()
    {
        var config = Config(new Dictionary<string, string?> { ["Authentication:Email:Enabled"] = "false" });
        EmailAuthenticationOptions options = EmailAuthenticationOptions.Load(config, DevEnv());
        Assert.False(options.Enabled);
    }

    [Fact]
    public void Load_succeeds_with_valid_config()
    {
        EmailAuthenticationOptions options = EmailAuthenticationOptions.Load(Config(ValidConfig()), DevEnv());
        Assert.True(options.Enabled);
        Assert.Equal("https://auth.diyarak.app", options.Issuer);
        Assert.Equal("https://api.diyarak.app", options.Audience);
    }

    [Fact]
    public void Codes_for_new_numbers_are_limited_and_the_limit_can_be_set()
    {
        Dictionary<string, string?> values = ValidConfig();
        Assert.Equal(100, EmailAuthenticationOptions.Load(Config(values), DevEnv()).UnusedNewAddressCodesPerHour);

        values["Authentication:Email:UnusedNewAddressCodesPerHour"] = "500";
        Assert.Equal(500, EmailAuthenticationOptions.Load(Config(values), DevEnv()).UnusedNewAddressCodesPerHour);

        values["Authentication:Email:UnusedNewAddressCodesPerHour"] = "0";
        Assert.Throws<InvalidOperationException>(() => EmailAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Theory]
    [InlineData("not-a-url")]
    [InlineData("*")]
    [InlineData("https://auth.*.app")]
    public void Load_rejects_invalid_issuer(string issuer)
    {
        var values = ValidConfig();
        values["Authentication:Email:Issuer"] = issuer;
        Assert.Throws<InvalidOperationException>(() =>
            EmailAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_wildcard_audience()
    {
        var values = ValidConfig();
        values["Authentication:Email:Audience"] = "*";
        Assert.Throws<InvalidOperationException>(() =>
            EmailAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_non_base64_signing_key()
    {
        var values = ValidConfig();
        values["Authentication:Email:SigningKey"] = "not-base64!!!";
        Assert.Throws<InvalidOperationException>(() =>
            EmailAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_short_signing_key()
    {
        var values = ValidConfig();
        values["Authentication:Email:SigningKey"] = Convert.ToBase64String(new byte[16]);
        Assert.Throws<InvalidOperationException>(() =>
            EmailAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Theory]
    [InlineData("4")]
    [InlineData("1441")]
    public void Load_rejects_invalid_lifetime(string minutes)
    {
        var values = ValidConfig();
        values["Authentication:Email:AccessTokenLifetimeMinutes"] = minutes;
        Assert.Throws<InvalidOperationException>(() =>
            EmailAuthenticationOptions.Load(Config(values), DevEnv()));
    }

    [Fact]
    public void Load_rejects_dev_log_sender_in_production()
    {
        Assert.Throws<InvalidOperationException>(() =>
            EmailAuthenticationOptions.Load(Config(ValidConfig("DevelopmentLog")), ProdEnv()));
    }

    [Fact]
    public void Load_accepts_http_gateway_in_production()
    {
        EmailAuthenticationOptions options =
            EmailAuthenticationOptions.Load(Config(ValidConfig("Smtp")), ProdEnv());
        Assert.Equal("Smtp", options.OtpSender);
    }

    [Fact]
    public void MinimumSigningKeyBytes_is_32()
    {
        Assert.Equal(32, EmailAuthenticationOptions.MinimumSigningKeyBytes);
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
