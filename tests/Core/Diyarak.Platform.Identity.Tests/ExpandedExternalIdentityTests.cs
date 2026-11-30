using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedExternalIdentityTests
{
    [Fact]
    public void Constructor_rejects_null_issuer()
    {
        Assert.Throws<ArgumentException>(() => new ExternalIdentity(null!, "subject"));
    }

    [Fact]
    public void Constructor_rejects_null_subject()
    {
        Assert.Throws<ArgumentException>(() => new ExternalIdentity("issuer", null!));
    }

    [Fact]
    public void Record_equality_same_values()
    {
        var a = new ExternalIdentity("https://idp.example.com/", "user-123");
        var b = new ExternalIdentity("https://idp.example.com/", "user-123");
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_inequality_different_issuer()
    {
        var a = new ExternalIdentity("https://idp1.example.com/", "user-123");
        var b = new ExternalIdentity("https://idp2.example.com/", "user-123");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Record_inequality_different_subject()
    {
        var a = new ExternalIdentity("https://idp.example.com/", "user-123");
        var b = new ExternalIdentity("https://idp.example.com/", "user-456");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Issuer_is_case_sensitive()
    {
        var a = new ExternalIdentity("https://IDP.example.com/", "user");
        var b = new ExternalIdentity("https://idp.example.com/", "user");
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Subject_preserves_exact_casing()
    {
        var identity = new ExternalIdentity("iss", "Subject-ABC");
        Assert.Equal("Subject-ABC", identity.Subject);
    }
}
