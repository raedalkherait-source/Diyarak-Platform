namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class EmailAddressTests
{
    [Fact]
    public void Create_normalizes_to_lowercase()
    {
        Assert.Equal("person@example.com", EmailAddress.Create("Person@Example.COM").Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        Assert.Equal("test@example.com", EmailAddress.Create("  test@example.com  ").Value);
    }

    [Theory]
    [InlineData("bad")]
    [InlineData("a@")]
    [InlineData("@example.com")]
    [InlineData("")]
    public void Create_rejects_invalid(string value)
    {
        Assert.Throws<ArgumentException>(() => EmailAddress.Create(value));
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => EmailAddress.Create(null!));
    }

    [Fact]
    public void TryCreate_returns_true_for_valid()
    {
        Assert.True(EmailAddress.TryCreate("test@example.com", out EmailAddress? email));
        Assert.Equal("test@example.com", email!.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad")]
    [InlineData("a@")]
    public void TryCreate_returns_false_for_invalid(string? value)
    {
        Assert.False(EmailAddress.TryCreate(value, out EmailAddress? email));
        Assert.Null(email);
    }

    [Fact]
    public void ToString_returns_value()
    {
        Assert.Equal("test@example.com", EmailAddress.Create("test@example.com").ToString());
    }

    [Fact]
    public void Record_equality()
    {
        EmailAddress a = EmailAddress.Create("test@example.com");
        EmailAddress b = EmailAddress.Create("TEST@EXAMPLE.COM");
        Assert.Equal(a, b);
    }
}
