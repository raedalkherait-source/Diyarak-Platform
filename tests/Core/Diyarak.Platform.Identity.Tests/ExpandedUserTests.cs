using Diyarak.Platform.Domain.Primitives;
using Xunit;

namespace Diyarak.Platform.Identity.Tests;

public sealed class ExpandedUserTests
{
    private static EmailAddress Email(string v) => EmailAddress.Create(v);

    [Fact]
    public void Constructor_sets_id_and_email()
    {
        var id = Guid.NewGuid();
        var email = Email("user@example.com");
        var user = new User(id, email);
        Assert.Equal(id, user.Id);
        Assert.Equal(email, user.Email);
    }

    [Fact]
    public void Constructor_rejects_null_email()
    {
        Assert.Throws<ArgumentNullException>(() => new User(Guid.NewGuid(), null!));
    }

    [Fact]
    public void ChangeEmail_updates_email()
    {
        var user = new User(Guid.NewGuid(), Email("old@example.com"));
        user.ChangeEmail(Email("new@example.com"));
        Assert.Equal("new@example.com", user.Email.Value);
    }

    [Fact]
    public void ChangeEmail_raises_domain_event()
    {
        var user = new User(Guid.NewGuid(), Email("old@example.com"));
        user.ChangeEmail(Email("new@example.com"));
        var events = user.DomainEvents;
        Assert.Single(events);
        var evt = Assert.IsType<UserEmailChangedDomainEvent>(events.First());
        Assert.Equal(user.Id, evt.UserId);
        Assert.Equal("new@example.com", evt.Email.Value);
    }

    [Fact]
    public void ChangeEmail_same_email_no_event()
    {
        var user = new User(Guid.NewGuid(), Email("same@example.com"));
        user.ChangeEmail(Email("same@example.com"));
        Assert.Empty(user.DomainEvents);
    }

    [Fact]
    public void ChangeEmail_rejects_null()
    {
        var user = new User(Guid.NewGuid(), Email("user@example.com"));
        Assert.Throws<ArgumentNullException>(() => user.ChangeEmail(null!));
    }

    [Fact]
    public void ChangeEmail_twice_raises_two_events()
    {
        var user = new User(Guid.NewGuid(), Email("a@example.com"));
        user.ChangeEmail(Email("b@example.com"));
        user.ChangeEmail(Email("c@example.com"));
        Assert.Equal(2, user.DomainEvents.Count);
    }
}
