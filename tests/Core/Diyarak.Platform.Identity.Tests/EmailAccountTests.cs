using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class EmailAccountTests
{
    private static readonly EmailAddress ValidEmail = EmailAddress.Create("u963944123456@example.test");
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void Constructor_sets_all_fields()
    {
        Guid userId = Guid.NewGuid();
        var account = new EmailAccount(ValidEmail, userId, Now);

        Assert.Equal(ValidEmail, account.Email);
        Assert.Equal(userId, account.UserId);
        Assert.Equal(Now, account.CreatedAt);
    }

    [Fact]
    public void Constructor_rejects_null_email()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new EmailAccount(null!, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Constructor_rejects_empty_user_id()
    {
        Assert.Throws<ArgumentException>(() =>
            new EmailAccount(ValidEmail, Guid.Empty, Now));
    }

    [Fact]
    public void Record_equality_by_value()
    {
        Guid userId = Guid.NewGuid();
        var a = new EmailAccount(ValidEmail, userId, Now);
        var b = new EmailAccount(ValidEmail, userId, Now);
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_inequality_for_different_users()
    {
        var a = new EmailAccount(ValidEmail, Guid.NewGuid(), Now);
        var b = new EmailAccount(ValidEmail, Guid.NewGuid(), Now);
        Assert.NotEqual(a, b);
    }
}
