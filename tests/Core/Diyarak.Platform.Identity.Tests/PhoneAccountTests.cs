using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class PhoneAccountTests
{
    private static readonly PhoneNumber ValidPhone = PhoneNumber.Create("+963944123456");
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void Constructor_sets_all_fields()
    {
        Guid userId = Guid.NewGuid();
        var account = new PhoneAccount(ValidPhone, userId, Now);

        Assert.Equal(ValidPhone, account.PhoneNumber);
        Assert.Equal(userId, account.UserId);
        Assert.Equal(Now, account.CreatedAt);
    }

    [Fact]
    public void Constructor_rejects_null_phone()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new PhoneAccount(null!, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Constructor_rejects_empty_user_id()
    {
        Assert.Throws<ArgumentException>(() =>
            new PhoneAccount(ValidPhone, Guid.Empty, Now));
    }

    [Fact]
    public void Record_equality_by_value()
    {
        Guid userId = Guid.NewGuid();
        var a = new PhoneAccount(ValidPhone, userId, Now);
        var b = new PhoneAccount(ValidPhone, userId, Now);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_inequality_for_different_users()
    {
        var a = new PhoneAccount(ValidPhone, Guid.NewGuid(), Now);
        var b = new PhoneAccount(ValidPhone, Guid.NewGuid(), Now);
        Assert.NotEqual(a, b);
    }
}
