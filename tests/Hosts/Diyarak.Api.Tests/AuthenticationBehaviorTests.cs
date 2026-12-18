using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class AuthenticationBehaviorTests : IDisposable
{
    private readonly TestApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Missing_token_returns_401_on_protected_endpoint()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/mine?page=0");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Malformed_token_returns_401()
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "not-a-jwt");

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/mine?page=0");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Expired_token_returns_401()
    {
        DateTime past = DateTime.UtcNow.AddHours(-2);
        string token = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = TestApiFactory.TestIssuer,
            Audience = TestApiFactory.TestAudience,
            IssuedAt = past,
            NotBefore = past,
            Expires = past.AddMinutes(5),
            TokenType = "at+jwt",
            Subject = new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString("D"))]),
            SigningCredentials = new SigningCredentials(TestApiFactory.TestSigningKey, SecurityAlgorithms.HmacSha256),
        });

        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/mine?page=0");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_audience_token_returns_401()
    {
        DateTime now = DateTime.UtcNow;
        string token = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = TestApiFactory.TestIssuer,
            Audience = "wrong-audience",
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            TokenType = "at+jwt",
            Subject = new ClaimsIdentity([new Claim("sub", Guid.NewGuid().ToString("D"))]),
            SigningCredentials = new SigningCredentials(TestApiFactory.TestSigningKey, SecurityAlgorithms.HmacSha256),
        });

        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/mine?page=0");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Valid_token_grants_access_to_protected_endpoint()
    {
        HttpClient client = _factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.GetAsync("/api/market/listings/mine?page=0");

        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_endpoints_allow_unauthenticated_access()
    {
        HttpClient client = _factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/listings?page=0");

        Assert.NotEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase;
}
