using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.SharedKernel;

namespace Diyarak.Platform.Identity;

/// <summary>
/// A one-time code sent to an email address to prove possession of that address.
/// The code itself is never stored; only a hash supplied by the application layer.
/// </summary>
public sealed class EmailVerificationChallenge : AggregateRoot<Guid>
{
    public const int MaximumFailedAttempts = 5;

    private EmailVerificationChallenge(
        Guid id,
        EmailAddress email,
        string codeHash,
        DateTimeOffset issuedAt,
        DateTimeOffset expiresAt,
        int failedAttempts,
        DateTimeOffset? consumedAt,
        bool deliveryFailed,
        bool addressRefused)
        : base(id)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentException.ThrowIfNullOrWhiteSpace(codeHash);

        if (expiresAt <= issuedAt)
        {
            throw new ArgumentException(
                "A verification challenge must expire after it is issued.",
                nameof(expiresAt));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(failedAttempts);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            failedAttempts,
            MaximumFailedAttempts);

        Email = email;
        CodeHash = codeHash;
        IssuedAt = issuedAt;
        ExpiresAt = expiresAt;
        FailedAttempts = failedAttempts;
        ConsumedAt = consumedAt;
        DeliveryFailed = deliveryFailed;
        AddressRefused = addressRefused;
    }

    public EmailAddress Email { get; }

    public string CodeHash { get; }

    public DateTimeOffset IssuedAt { get; }

    public DateTimeOffset ExpiresAt { get; }

    public int FailedAttempts { get; private set; }

    public DateTimeOffset? ConsumedAt { get; private set; }

    /// <summary>No email provider took the message, so nobody received this code.</summary>
    public bool DeliveryFailed { get; private set; }

    /// <summary>The mail server did not take this address, so nobody received this code either (ADR-0302).</summary>
    public bool AddressRefused { get; private set; }

    public static EmailVerificationChallenge Issue(
        Guid id,
        EmailAddress email,
        string codeHash,
        DateTimeOffset issuedAt,
        TimeSpan lifetime)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException(
                "Challenge identifier cannot be empty.",
                nameof(id));
        }

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            lifetime,
            TimeSpan.Zero);

        return new EmailVerificationChallenge(
            id,
            email,
            codeHash,
            issuedAt,
            issuedAt.Add(lifetime),
            failedAttempts: 0,
            consumedAt: null,
            deliveryFailed: false,
            addressRefused: false);
    }

    public static EmailVerificationChallenge Restore(
        Guid id,
        EmailAddress email,
        string codeHash,
        DateTimeOffset issuedAt,
        DateTimeOffset expiresAt,
        int failedAttempts,
        DateTimeOffset? consumedAt,
        bool deliveryFailed = false,
        bool addressRefused = false) =>
        new(
            id,
            email,
            codeHash,
            issuedAt,
            expiresAt,
            failedAttempts,
            consumedAt,
            deliveryFailed,
            addressRefused);

    public void MarkDeliveryFailed() => DeliveryFailed = true;

    public void MarkAddressRefused() => AddressRefused = true;

    public bool IsOpen(DateTimeOffset now) =>
        ConsumedAt is null &&
        FailedAttempts < MaximumFailedAttempts &&
        now < ExpiresAt;

    /// <summary>
    /// Records a verification attempt. <paramref name="codeMatches"/> is computed by the caller
    /// with a constant-time comparison of code hashes.
    /// </summary>
    public EmailVerificationOutcome Attempt(
        bool codeMatches,
        DateTimeOffset now)
    {
        if (ConsumedAt is not null)
            return EmailVerificationOutcome.AlreadyUsed;

        if (FailedAttempts >= MaximumFailedAttempts)
            return EmailVerificationOutcome.TooManyAttempts;

        if (now >= ExpiresAt)
            return EmailVerificationOutcome.Expired;

        if (!codeMatches)
        {
            FailedAttempts++;

            return FailedAttempts >= MaximumFailedAttempts
                ? EmailVerificationOutcome.TooManyAttempts
                : EmailVerificationOutcome.InvalidCode;
        }

        ConsumedAt = now;
        return EmailVerificationOutcome.Verified;
    }
}
