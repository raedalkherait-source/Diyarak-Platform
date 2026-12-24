using Diyarak.Api.Authentication.Phone;
using Diyarak.Platform.Identity.Application;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class JwtAccessTokenIssuerTests
{
    private static readonly byte[] KeyBytes = new byte[32];
    private static readonly DateTimeOffset Now = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);

    static JwtAccessTokenIssuerTests()
    {
        System.Security.Cryptography.RandomNumberGenerator.Fill(KeyBytes);
    }

    private static PhoneAuthenticationOptions LoadOptions(int lifetimeMinutes = 60) =>
        PhoneAuthenticationOptions.Load(
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Authentication:Phone:Enabled"] = "true",
                    ["Authentication:Phone:Issuer"] = "https://auth.diyarak.app",
                    ["Authentication:Phone:Audience"] = "https://api.diyarak.app",
                    ["Authentication:Phone:SigningKey"] = Convert.ToBase64String(KeyBytes),
                    ["Authentication:Phone:AccessTokenLifetimeMinutes"] = lifetimeMinutes.ToString(),
                    ["Authentication:Phone:OtpSender"] = "DevelopmentLog",
                })
                .Build(),
            new FakeHostEnvironment());


    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    [Fact]
    public void Issue_returns_valid_jwt()
    {
        var options = LoadOptions();
        var issuer = new JwtAccessTokenIssuer(options, new FakeTimeProvider(Now));

        IssuedAccessToken token = issuer.Issue(Guid.NewGuid());

        Assert.NotNull(token.Value);
        Assert.True(token.Value.Length > 0);
        Assert.Equal(Now.AddMinutes(60), token.ExpiresAt);
    }

    [Fact]
    public async Task Issue_token_contains_correct_claims()
    {
        var options = LoadOptions();
        var key = JwtAccessTokenIssuer.CreateSigningKey(options);
        var issuer = new JwtAccessTokenIssuer(options, new FakeTimeProvider(Now));
        Guid userId = Guid.NewGuid();

        IssuedAccessToken token = issuer.Issue(userId);

        var handler = new JsonWebTokenHandler();
        TokenValidationResult result = await handler.ValidateTokenAsync(token.Value, new TokenValidationParameters
        {
            ValidIssuer = "https://auth.diyarak.app",
            ValidAudience = "https://api.diyarak.app",
            IssuerSigningKey = key,
            ValidateLifetime = false,
        });

        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal(userId.ToString("D"), result.Claims[JwtRegisteredClaimNames.Sub]?.ToString());
        Assert.NotNull(result.Claims[JwtRegisteredClaimNames.Jti]);
    }

    [Fact]
    public void A_token_names_its_session_only_when_it_has_one()
    {
        var issuer = new JwtAccessTokenIssuer(LoadOptions(), new FakeTimeProvider(Now));
        Guid sessionId = Guid.NewGuid();

        JsonWebToken withSession = new JsonWebTokenHandler().ReadJsonWebToken(issuer.Issue(Guid.NewGuid(), sessionId).Value);
        JsonWebToken withoutSession = new JsonWebTokenHandler().ReadJsonWebToken(issuer.Issue(Guid.NewGuid()).Value);

        Assert.Equal(sessionId.ToString("D"), withSession.GetClaim(JwtAccessTokenIssuer.SessionIdClaim).Value);
        Assert.False(withoutSession.TryGetClaim(JwtAccessTokenIssuer.SessionIdClaim, out _));
    }

    [Fact]
    public void Issue_rejects_empty_user_id()
    {
        var issuer = new JwtAccessTokenIssuer(LoadOptions(), new FakeTimeProvider(Now));
        Assert.Throws<ArgumentException>(() => issuer.Issue(Guid.Empty));
    }

    [Fact]
    public void Issuer_property_returns_configured_value()
    {
        var issuer = new JwtAccessTokenIssuer(LoadOptions(), new FakeTimeProvider(Now));
        Assert.Equal("https://auth.diyarak.app", issuer.Issuer);
    }

    [Fact]
    public void Issue_respects_custom_lifetime()
    {
        var issuer = new JwtAccessTokenIssuer(LoadOptions(lifetimeMinutes: 30), new FakeTimeProvider(Now));
        IssuedAccessToken token = issuer.Issue(Guid.NewGuid());
        Assert.Equal(Now.AddMinutes(30), token.ExpiresAt);
    }

    [Fact]
    public void CreateSigningKey_returns_symmetric_key()
    {
        SymmetricSecurityKey key = JwtAccessTokenIssuer.CreateSigningKey(LoadOptions());
        Assert.Equal(32, key.KeySize / 8);
    }
}
