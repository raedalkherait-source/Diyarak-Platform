using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity;

/// <summary>
/// An account that an administrator lets somebody have at another number, because they can neither sign
/// in with the old one nor use a device (ADR-0270). It is over as soon as somebody uses the account.
/// </summary>
public sealed record PhoneTransfer(Guid UserId, PhoneNumber NewNumber, DateTimeOffset RequestedAt)
{
    /// <summary>For whoever holds the old number or a device to object.</summary>
    public static readonly TimeSpan WaitingPeriod = TimeSpan.FromDays(7);

    /// <summary>Afterwards the account stays where it is.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    public DateTimeOffset ReadyAt => RequestedAt + WaitingPeriod;

    public DateTimeOffset ExpiresAt => RequestedAt + Lifetime;
}
