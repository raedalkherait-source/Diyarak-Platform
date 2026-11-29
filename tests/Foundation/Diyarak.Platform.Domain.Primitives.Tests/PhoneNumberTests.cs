namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class PhoneNumberTests
{
    [Theory]
    [InlineData("+963944123456")]
    [InlineData("+4915112345678")]
    [InlineData("+12345678")]
    [InlineData("+123456789012345")]
    public void Create_accepts_valid_e164(string value)
    {
        Assert.Equal(value, PhoneNumber.Create(value).Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        Assert.Equal("+963944123456", PhoneNumber.Create("  +963944123456  ").Value);
    }

    [Theory]
    [InlineData("0944123456")]
    [InlineData("+012345678")]
    [InlineData("+1234567")]
    [InlineData("+1234567890123456")]
    [InlineData("not-a-number")]
    [InlineData("+")]
    public void Create_rejects_invalid(string value)
    {
        Assert.Throws<ArgumentException>(() => PhoneNumber.Create(value));
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => PhoneNumber.Create(null!));
    }

    [Fact]
    public void Create_rejects_whitespace()
    {
        Assert.Throws<ArgumentException>(() => PhoneNumber.Create("   "));
    }

    [Fact]
    public void TryCreate_returns_true_for_valid()
    {
        Assert.True(PhoneNumber.TryCreate("+963944123456", out PhoneNumber? phone));
        Assert.Equal("+963944123456", phone!.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("0944123456")]
    [InlineData("+012345678")]
    public void TryCreate_returns_false_for_invalid(string? value)
    {
        Assert.False(PhoneNumber.TryCreate(value, out PhoneNumber? phone));
        Assert.Null(phone);
    }

    [Fact]
    public void ToString_returns_value()
    {
        Assert.Equal("+963944123456", PhoneNumber.Create("+963944123456").ToString());
    }

    [Fact]
    public void Record_equality()
    {
        PhoneNumber a = PhoneNumber.Create("+963944123456");
        PhoneNumber b = PhoneNumber.Create("+963944123456");
        Assert.Equal(a, b);
    }
}
