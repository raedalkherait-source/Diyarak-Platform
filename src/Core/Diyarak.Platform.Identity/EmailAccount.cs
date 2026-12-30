using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity;

/// <summary>
/// Links a verified email address to exactly one internal user.
/// </summary>
public sealed record EmailAccount
{
    public EmailAccount(
        EmailAddress email,
        Guid userId,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(email);

        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "User identifier cannot be empty.",
                nameof(userId));
        }

        Email = email;
        UserId = userId;
        CreatedAt = createdAt;
    }

    public EmailAddress Email { get; }

    public Guid UserId { get; }

    public DateTimeOffset CreatedAt { get; }

    /// <summary>The same account under another address (ADR-0269).</summary>
    public EmailAccount WithEmail(EmailAddress email) => new(email, UserId, CreatedAt);
}
