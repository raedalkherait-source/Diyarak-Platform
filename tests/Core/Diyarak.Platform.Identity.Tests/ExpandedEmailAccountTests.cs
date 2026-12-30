using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedEmailAccountTests
{
    private static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_sets_email()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        var account = new EmailAccount(email, Guid.NewGuid(), Now);
        Assert.Equal(email, account.Email);
    }

    [Fact]
    public void Constructor_sets_created_at()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        var account = new EmailAccount(email, Guid.NewGuid(), Now);
        Assert.Equal(Now, account.CreatedAt);
    }

    [Fact]
    public void Constructor_accepts_different_email_formats()
    {
        var email = EmailAddress.Create("name+tag@example.test");
        Guid userId = Guid.NewGuid();
        var account = new EmailAccount(email, userId, Now);
        Assert.Equal("name+tag@example.test", account.Email.ToString());
    }

    [Fact]
    public void Equality_same_values_are_equal()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        Guid userId = Guid.NewGuid();
        var a = new EmailAccount(email, userId, Now);
        var b = new EmailAccount(email, userId, Now);
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
    }

    [Fact]
    public void Inequality_different_email()
    {
        Guid userId = Guid.NewGuid();
        var a = new EmailAccount(EmailAddress.Create("u963944111111@example.test"), userId, Now);
        var b = new EmailAccount(EmailAddress.Create("u963944222222@example.test"), userId, Now);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Inequality_different_user_id()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        var a = new EmailAccount(email, Guid.NewGuid(), Now);
        var b = new EmailAccount(email, Guid.NewGuid(), Now);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Inequality_different_created_at()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        Guid userId = Guid.NewGuid();
        var a = new EmailAccount(email, userId, Now);
        var b = new EmailAccount(email, userId, Now.AddMinutes(1));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Constructor_rejects_null_email()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new EmailAccount(null!, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Constructor_rejects_empty_guid()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        Assert.Throws<ArgumentException>(() =>
            new EmailAccount(email, Guid.Empty, Now));
    }

    [Fact]
    public void Constructor_accepts_min_date_offset()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        var account = new EmailAccount(email, Guid.NewGuid(), DateTimeOffset.MinValue);
        Assert.Equal(DateTimeOffset.MinValue, account.CreatedAt);
    }

    [Fact]
    public void ToString_returns_meaningful_representation()
    {
        var email = EmailAddress.Create("u963944123456@example.test");
        Guid userId = Guid.NewGuid();
        var account = new EmailAccount(email, userId, Now);
        string str = account.ToString()!;
        Assert.NotNull(str);
        Assert.NotEmpty(str);
    }
}
