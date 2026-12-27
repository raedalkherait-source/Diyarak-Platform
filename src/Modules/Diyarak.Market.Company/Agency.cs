using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

/// <summary>
/// A real-estate agency (مكتب عقاري) owned by one user. Its verification badge is granted by
/// moderators and is lost when the agency is renamed, so a verified name cannot be reused for
/// another identity (ADR-0068).
/// </summary>
public sealed class Agency : AggregateRoot<Guid>
{
    public const int MinimumNameLength = 2;
    public const int MaximumNameLength = 80;
    public const int MaximumDescriptionLength = 1000;
    public const int MaximumCityLength = 100;
    public const int MaximumRegistrationLength = 60;
    public const int MaximumNoteLength = 500;
    public const int MaximumSuspensionReasonLength = 500;

    private Agency(Guid id, Guid ownerUserId, long version)
        : base(id)
    {
        if (ownerUserId == Guid.Empty)
            throw new ArgumentException("An agency needs an owner.", nameof(ownerUserId));

        OwnerUserId = ownerUserId;
        Version = version;
        Name = string.Empty;
        City = string.Empty;
    }

    public Guid OwnerUserId { get; }

    public long Version { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    /// <summary>Governorate code (validated by the application layer against the Syrian list).</summary>
    public string? Governorate { get; private set; }

    public string City { get; private set; }

    public AgencyVerificationStatus VerificationStatus { get; private set; }

    /// <summary>Commercial registration or licence number submitted with the request.</summary>
    public string? RegistrationNumber { get; private set; }

    /// <summary>Moderator note on rejection.</summary>
    public string? VerificationNote { get; private set; }

    public DateTimeOffset? VerifiedAt { get; private set; }

    /// <summary>Why moderators took the agency down (ADR-0196); <see langword="null"/> unless they did.</summary>
    public string? SuspensionReason { get; private set; }

    /// <summary>
    /// When the agency got a name that moderators see first, or when the owner said that the suspended agency
    /// is corrected; <see langword="null"/> unless it waits for an answer.
    /// </summary>
    public DateTimeOffset? ReviewRequestedAt { get; private set; }

    /// <summary>Visitors see neither the agency nor its projects. The owner's listings stay, without the agency.</summary>
    public bool IsSuspended => SuspensionReason is not null;

    /// <summary>Whether the name waits for moderators before visitors see it (ADR-0203).</summary>
    public bool IsAwaitingApproval => ReviewRequestedAt is not null && !IsSuspended;

    /// <summary>Whether visitors see the agency.</summary>
    public bool IsPublic => !IsSuspended && !IsAwaitingApproval;

    public bool IsVerified => VerificationStatus == AgencyVerificationStatus.Verified;

    public static Agency Create(Guid id, Guid ownerUserId, string name, string? description, string? governorate, string city)
    {
        var agency = new Agency(id, ownerUserId, 1);
        agency.UpdateProfile(name, description, governorate, city);
        return agency;
    }

    /// <summary>Rebuilds a stored agency; persistence only.</summary>
    public static Agency Restore(
        Guid id,
        Guid ownerUserId,
        long version,
        string name,
        string? description,
        string? governorate,
        string city,
        AgencyVerificationStatus status,
        string? registrationNumber,
        string? verificationNote,
        DateTimeOffset? verifiedAt,
        string? suspensionReason = null,
        DateTimeOffset? reviewRequestedAt = null)
    {
        var agency = new Agency(id, ownerUserId, version);
        agency.SetProfile(name, description, governorate, city);
        if (!Enum.IsDefined(status))
            throw new InvalidOperationException("Stored agency verification status is unsupported.");
        agency.VerificationStatus = status;
        agency.RegistrationNumber = registrationNumber;
        agency.VerificationNote = verificationNote;
        agency.VerifiedAt = verifiedAt;
        agency.SuspensionReason = suspensionReason;
        agency.ReviewRequestedAt = reviewRequestedAt;
        return agency;
    }

    public void UpdateProfile(string name, string? description, string? governorate, string city)
    {
        string previousName = Name;
        SetProfile(name, description, governorate, city);

        bool renamed = previousName.Length > 0 && !string.Equals(previousName, Name, StringComparison.Ordinal);
        if (renamed && VerificationStatus is AgencyVerificationStatus.Verified or AgencyVerificationStatus.Pending)
        {
            VerificationStatus = AgencyVerificationStatus.None;
            VerifiedAt = null;
            VerificationNote = null;
        }
    }

    public void RequestVerification(string registrationNumber)
    {
        if (IsSuspended || VerificationStatus is not (AgencyVerificationStatus.None or AgencyVerificationStatus.Rejected))
            throw new InvalidOperationException("Verification can be requested only when none is pending or granted.");

        string trimmed = Required(registrationNumber, MaximumRegistrationLength, nameof(registrationNumber));
        RegistrationNumber = trimmed;
        VerificationStatus = AgencyVerificationStatus.Pending;
        VerificationNote = null;
    }

    public void Verify(DateTimeOffset at)
    {
        if (VerificationStatus != AgencyVerificationStatus.Pending)
            throw new InvalidOperationException("Only a pending agency can be verified.");

        VerificationStatus = AgencyVerificationStatus.Verified;
        VerifiedAt = at;
        VerificationNote = null;
        ReviewRequestedAt = null;
    }

    public void Reject(string note)
    {
        if (VerificationStatus != AgencyVerificationStatus.Pending)
            throw new InvalidOperationException("Only a pending agency can be rejected.");

        VerificationNote = Required(note, MaximumNoteLength, nameof(note));
        VerificationStatus = AgencyVerificationStatus.Rejected;
    }

    /// <summary>
    /// Visitors do not see the agency before moderators have seen its new name. A suspended one stays as it
    /// is: moderators look at it before it is back.
    /// </summary>
    public void HoldForApproval(DateTimeOffset since)
    {
        if (!IsSuspended)
            ReviewRequestedAt ??= since;
    }

    /// <summary>Moderators agree with the name, and visitors see the agency.</summary>
    public void Approve()
    {
        if (!IsAwaitingApproval)
            throw new InvalidOperationException("The agency does not wait for moderators.");

        ReviewRequestedAt = null;
    }

    /// <summary>
    /// Moderators take the agency down. Its badge, or its request for one, goes with it: once it is back it
    /// asks again.
    /// </summary>
    public void Suspend(string reason)
    {
        string kept = CheckedReason(reason);
        if (IsSuspended)
            throw new InvalidOperationException("Moderators took the agency down already.");

        SuspensionReason = kept;
        ReviewRequestedAt = null;
        VerificationStatus = AgencyVerificationStatus.None;
        VerifiedAt = null;
        VerificationNote = null;
    }

    /// <summary>The owner says that the agency is corrected. Asking again keeps the first request's time.</summary>
    public void RequestReview(DateTimeOffset requestedAt)
    {
        EnsureSuspended();
        ReviewRequestedAt ??= requestedAt;
    }

    /// <summary>Moderators looked again and keep the agency down, with what is still wrong. Any request is answered.</summary>
    public void KeepSuspended(string reason)
    {
        string kept = CheckedReason(reason);
        EnsureSuspended();
        SuspensionReason = kept;
        ReviewRequestedAt = null;
    }

    /// <summary>Moderators show an agency again that they took down.</summary>
    public void Reinstate()
    {
        EnsureSuspended();
        SuspensionReason = null;
        ReviewRequestedAt = null;
    }

    private void EnsureSuspended()
    {
        if (SuspensionReason is null)
            throw new InvalidOperationException("Moderators did not take the agency down.");
    }

    private static string CheckedReason(string reason)
    {
        string? trimmed = reason?.Trim();
        if (trimmed is not { Length: > 0 and <= MaximumSuspensionReasonLength } || trimmed.Any(char.IsControl))
            throw new ArgumentException($"A reason of at most {MaximumSuspensionReasonLength} characters is required.", nameof(reason));

        return trimmed;
    }

    private void SetProfile(string name, string? description, string? governorate, string city)
    {
        string trimmedName = Required(name, MaximumNameLength, nameof(name));
        if (trimmedName.Length < MinimumNameLength)
            throw new ArgumentException("The agency name is too short.", nameof(name));

        Name = trimmedName;
        Description = Optional(description, MaximumDescriptionLength, nameof(description), allowLineBreaks: true);
        Governorate = Optional(governorate, 40, nameof(governorate));
        City = Required(city, MaximumCityLength, nameof(city));
    }

    private static string Required(string value, int maximum, string parameter) =>
        Optional(value, maximum, parameter) ?? throw new ArgumentException("A value is required.", parameter);

    private static string? Optional(string? value, int maximum, string parameter, bool allowLineBreaks = false)
    {
        string? trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;

        if (trimmed.Length > maximum)
            throw new ArgumentException($"The value exceeds {maximum} characters.", parameter);

        if (trimmed.Any(character => char.IsControl(character) && !(allowLineBreaks && character is '\n' or '\r')))
            throw new ArgumentException("The value contains control characters.", parameter);

        return trimmed;
    }

    /// <summary>Takes the version its changes were stored under, so that the next change can build on it.</summary>
    public void SavedAs(long version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(version, Version);
        Version = version;
    }
}
