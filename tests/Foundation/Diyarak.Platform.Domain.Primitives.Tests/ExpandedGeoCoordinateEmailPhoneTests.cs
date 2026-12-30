namespace Diyarak.Platform.Domain.Primitives.Tests;

public sealed class ExpandedGeoCoordinateTests
{
    [Fact]
    public void Valid_syrian_coordinates()
    {
        var geo = new GeoCoordinate(33.5138, 36.2765);
        Assert.Equal(33.5138, geo.Latitude);
        Assert.Equal(36.2765, geo.Longitude);
    }

    [Fact]
    public void Boundary_latitude_values()
    {
        var south = new GeoCoordinate(-90, 0);
        var north = new GeoCoordinate(90, 0);
        Assert.Equal(-90, south.Latitude);
        Assert.Equal(90, north.Latitude);
    }

    [Fact]
    public void Boundary_longitude_values()
    {
        var west = new GeoCoordinate(0, -180);
        var east = new GeoCoordinate(0, 180);
        Assert.Equal(-180, west.Longitude);
        Assert.Equal(180, east.Longitude);
    }

    [Fact]
    public void Rejects_latitude_out_of_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(-90.001, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(90.001, 0));
    }

    [Fact]
    public void Rejects_longitude_out_of_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(0, -180.001));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(0, 180.001));
    }

    [Fact]
    public void Rejects_nan_latitude()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(double.NaN, 0));
    }

    [Fact]
    public void Rejects_infinity_longitude()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GeoCoordinate(0, double.PositiveInfinity));
    }

    [Fact]
    public void Zero_coordinates()
    {
        var geo = new GeoCoordinate(0, 0);
        Assert.Equal(0, geo.Latitude);
        Assert.Equal(0, geo.Longitude);
    }

    [Fact]
    public void ToString_roundtrip_format()
    {
        var geo = new GeoCoordinate(33.5, 36.3);
        Assert.Equal("33.5,36.3", geo.ToString());
    }

    [Fact]
    public void Record_struct_equality()
    {
        var a = new GeoCoordinate(33.5, 36.3);
        var b = new GeoCoordinate(33.5, 36.3);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_struct_inequality()
    {
        var a = new GeoCoordinate(33.5, 36.3);
        var b = new GeoCoordinate(33.6, 36.3);
        Assert.NotEqual(a, b);
    }
}

public sealed class ExpandedEmailAddressTests
{
    [Theory]
    [InlineData("name.surname+tag@mail.example.co", true)]
    [InlineData("o'neil_1@example.com", true)]
    [InlineData("name@localhost", false)]
    [InlineData("name@[127.0.0.1]", false)]
    [InlineData("\"two words\"@example.com", false)]
    [InlineData("Name <name@example.com>", false)]
    [InlineData("a@b@example.com", false)]
    [InlineData(".name@example.com", false)]
    [InlineData("na..me@example.com", false)]
    [InlineData("name@-example.com", false)]
    [InlineData("name@example..com", false)]
    [InlineData("name@example.com\nBcc: other@example.com", false)]
    [InlineData("اسم@example.com", false)]
    public void Only_addresses_that_every_mail_server_takes_pass(string value, bool taken) =>
        Assert.Equal(taken, EmailAddress.TryCreate(value, out _));

    [Fact]
    public void Longer_addresses_than_a_mail_server_takes_do_not_pass()
    {
        Assert.True(EmailAddress.TryCreate($"{new string('a', 64)}@example.com", out _));
        Assert.False(EmailAddress.TryCreate($"{new string('a', 65)}@example.com", out _));
        Assert.False(EmailAddress.TryCreate($"name@{string.Concat(Enumerable.Repeat("example.", 32))}com", out _));
    }

    [Fact]
    public void Create_valid_email()
    {
        var email = EmailAddress.Create("Test@Example.COM");
        Assert.Equal("test@example.com", email.Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        var email = EmailAddress.Create("  user@example.com  ");
        Assert.Equal("user@example.com", email.Value);
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => EmailAddress.Create(null!));
    }

    [Fact]
    public void Create_rejects_empty()
    {
        Assert.ThrowsAny<ArgumentException>(() => EmailAddress.Create(""));
    }

    [Fact]
    public void Create_rejects_whitespace_only()
    {
        Assert.ThrowsAny<ArgumentException>(() => EmailAddress.Create("   "));
    }

    [Fact]
    public void Create_rejects_no_at_sign()
    {
        Assert.Throws<ArgumentException>(() => EmailAddress.Create("userexample.com"));
    }

    [Fact]
    public void TryCreate_returns_true_for_valid()
    {
        Assert.True(EmailAddress.TryCreate("user@example.com", out var email));
        Assert.Equal("user@example.com", email!.Value);
    }

    [Fact]
    public void TryCreate_returns_false_for_null()
    {
        Assert.False(EmailAddress.TryCreate(null, out var email));
        Assert.Null(email);
    }

    [Fact]
    public void TryCreate_returns_false_for_invalid()
    {
        Assert.False(EmailAddress.TryCreate("not-an-email", out _));
    }

    [Fact]
    public void ToString_returns_value()
    {
        var email = EmailAddress.Create("user@example.com");
        Assert.Equal("user@example.com", email.ToString());
    }

    [Fact]
    public void Record_equality()
    {
        var a = EmailAddress.Create("user@example.com");
        var b = EmailAddress.Create("USER@EXAMPLE.COM");
        Assert.Equal(a, b);
    }
}

public sealed class ExpandedPhoneNumberTests
{
    [Fact]
    public void Create_valid_syrian_number()
    {
        var phone = PhoneNumber.Create("+963944123456");
        Assert.Equal("+963944123456", phone.Value);
    }

    [Fact]
    public void Create_trims_whitespace()
    {
        var phone = PhoneNumber.Create("  +963944123456  ");
        Assert.Equal("+963944123456", phone.Value);
    }

    [Fact]
    public void Create_rejects_null()
    {
        Assert.ThrowsAny<ArgumentException>(() => PhoneNumber.Create(null!));
    }

    [Fact]
    public void Create_rejects_empty()
    {
        Assert.ThrowsAny<ArgumentException>(() => PhoneNumber.Create(""));
    }

    [Fact]
    public void Create_rejects_no_plus()
    {
        Assert.Throws<ArgumentException>(() => PhoneNumber.Create("963944123456"));
    }

    [Fact]
    public void Create_rejects_too_short()
    {
        Assert.Throws<ArgumentException>(() => PhoneNumber.Create("+1234567"));
    }

    [Fact]
    public void Create_rejects_too_long()
    {
        Assert.Throws<ArgumentException>(() => PhoneNumber.Create("+1234567890123456"));
    }

    [Fact]
    public void Create_rejects_leading_zero_after_plus()
    {
        Assert.Throws<ArgumentException>(() => PhoneNumber.Create("+0123456789"));
    }

    [Fact]
    public void TryCreate_returns_true_for_valid()
    {
        Assert.True(PhoneNumber.TryCreate("+963944123456", out var phone));
        Assert.Equal("+963944123456", phone!.Value);
    }

    [Fact]
    public void TryCreate_returns_false_for_null()
    {
        Assert.False(PhoneNumber.TryCreate(null, out _));
    }

    [Fact]
    public void TryCreate_returns_false_for_invalid()
    {
        Assert.False(PhoneNumber.TryCreate("not-a-phone", out _));
    }

    [Fact]
    public void Minimum_length_accepted()
    {
        var phone = PhoneNumber.Create("+12345678");
        Assert.Equal("+12345678", phone.Value);
    }

    [Fact]
    public void Maximum_length_accepted()
    {
        var phone = PhoneNumber.Create("+123456789012345");
        Assert.Equal("+123456789012345", phone.Value);
    }

    [Fact]
    public void ToString_returns_value()
    {
        var phone = PhoneNumber.Create("+963944123456");
        Assert.Equal("+963944123456", phone.ToString());
    }

    [Fact]
    public void Record_equality()
    {
        var a = PhoneNumber.Create("+963944123456");
        var b = PhoneNumber.Create("+963944123456");
        Assert.Equal(a, b);
    }
}
