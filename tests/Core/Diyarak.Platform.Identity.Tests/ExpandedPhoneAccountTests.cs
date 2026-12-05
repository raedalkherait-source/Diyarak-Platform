using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedPhoneAccountTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_sets_phone_number()
    {
        var phone = PhoneNumber.Create("+963944123456");
        var account = new PhoneAccount(phone, Guid.NewGuid(), Now);
        Assert.Equal(phone, account.PhoneNumber);
    }

    [Fact]
    public void Constructor_sets_created_at()
    {
        var phone = PhoneNumber.Create("+963944123456");
        var account = new PhoneAccount(phone, Guid.NewGuid(), Now);
        Assert.Equal(Now, account.CreatedAt);
    }

    [Fact]
    public void Constructor_accepts_different_phone_formats()
    {
        var phone = PhoneNumber.Create("+12025551234");
        Guid userId = Guid.NewGuid();
        var account = new PhoneAccount(phone, userId, Now);
        Assert.Equal("+12025551234", account.PhoneNumber.ToString());
    }

    [Fact]
    public void Equality_same_values_are_equal()
    {
        var phone = PhoneNumber.Create("+963944123456");
        Guid userId = Guid.NewGuid();
        var a = new PhoneAccount(phone, userId, Now);
        var b = new PhoneAccount(phone, userId, Now);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Inequality_different_phone()
    {
        Guid userId = Guid.NewGuid();
        var a = new PhoneAccount(PhoneNumber.Create("+963944111111"), userId, Now);
        var b = new PhoneAccount(PhoneNumber.Create("+963944222222"), userId, Now);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Inequality_different_user_id()
    {
        var phone = PhoneNumber.Create("+963944123456");
        var a = new PhoneAccount(phone, Guid.NewGuid(), Now);
        var b = new PhoneAccount(phone, Guid.NewGuid(), Now);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Inequality_different_created_at()
    {
        var phone = PhoneNumber.Create("+963944123456");
        Guid userId = Guid.NewGuid();
        var a = new PhoneAccount(phone, userId, Now);
        var b = new PhoneAccount(phone, userId, Now.AddMinutes(1));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Constructor_rejects_null_phone_number()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new PhoneAccount(null!, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Constructor_rejects_empty_guid()
    {
        var phone = PhoneNumber.Create("+963944123456");
        Assert.Throws<ArgumentException>(() =>
            new PhoneAccount(phone, Guid.Empty, Now));
    }

    [Fact]
    public void Constructor_accepts_min_date_offset()
    {
        var phone = PhoneNumber.Create("+963944123456");
        var account = new PhoneAccount(phone, Guid.NewGuid(), DateTimeOffset.MinValue);
        Assert.Equal(DateTimeOffset.MinValue, account.CreatedAt);
    }

    [Fact]
    public void ToString_returns_meaningful_representation()
    {
        var phone = PhoneNumber.Create("+963944123456");
        Guid userId = Guid.NewGuid();
        var account = new PhoneAccount(phone, userId, Now);
        string str = account.ToString()!;
        Assert.NotNull(str);
        Assert.NotEmpty(str);
    }
}
