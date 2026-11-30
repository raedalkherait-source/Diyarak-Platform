using System.Security.Claims;
using Diyarak.Api.Authentication;
using Diyarak.Platform.Identity;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ClaimsPrincipalExternalIdentityTests
{
    [Fact]
    public void Valid_iss_and_sub_extracts_identity()
    {
        ClaimsPrincipal principal = Create(("iss", "https://accounts.google.com"), ("sub", "user123"));

        bool result = principal.TryGetExternalIdentity(out ExternalIdentity? identity);

        Assert.True(result);
        Assert.NotNull(identity);
        Assert.Equal("https://accounts.google.com", identity.Issuer);
        Assert.Equal("user123", identity.Subject);
    }

    [Fact]
    public void Missing_iss_returns_false()
    {
        ClaimsPrincipal principal = Create(("sub", "user123"));

        Assert.False(principal.TryGetExternalIdentity(out _));
    }

    [Fact]
    public void Missing_sub_returns_false()
    {
        ClaimsPrincipal principal = Create(("iss", "https://example.com"));

        Assert.False(principal.TryGetExternalIdentity(out _));
    }

    [Fact]
    public void Empty_iss_returns_false()
    {
        ClaimsPrincipal principal = Create(("iss", ""), ("sub", "user123"));

        Assert.False(principal.TryGetExternalIdentity(out _));
    }

    [Fact]
    public void Whitespace_sub_returns_false()
    {
        ClaimsPrincipal principal = Create(("iss", "https://example.com"), ("sub", "  "));

        Assert.False(principal.TryGetExternalIdentity(out _));
    }

    [Fact]
    public void Duplicate_iss_returns_false()
    {
        ClaimsPrincipal principal = Create(
            ("iss", "https://a.com"), ("iss", "https://b.com"), ("sub", "user123"));

        Assert.False(principal.TryGetExternalIdentity(out _));
    }

    [Fact]
    public void Null_principal_throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => ((ClaimsPrincipal)null!).TryGetExternalIdentity(out _));
    }

    private static ClaimsPrincipal Create(params (string type, string value)[] claims)
    {
        ClaimsIdentity identity = new();
        foreach ((string type, string value) in claims)
            identity.AddClaim(new Claim(type, value));
        return new ClaimsPrincipal(identity);
    }
}
