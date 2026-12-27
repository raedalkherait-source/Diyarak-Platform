using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

public enum ContractorSpecialty
{
    GeneralConstruction = 1,
    InteriorDesign = 2,
    Plumbing = 3,
    Electrical = 4,
    Painting = 5,
    Tiling = 6,
    Carpentry = 7,
    Landscaping = 8,
    Demolition = 9,
    Surveying = 10,
}

public sealed class Contractor : AggregateRoot<Guid>
{
    public const int MinimumNameLength = 2;
    public const int MaximumNameLength = 100;
    public const int MaximumDescriptionLength = 2000;
    public const int MaximumPhoneLength = 20;
    public const int MaximumSuspensionReasonLength = 500;

    private Contractor(Guid id, Guid ownerUserId, long version)
        : base(id)
    {
        if (ownerUserId == Guid.Empty)
            throw new ArgumentException("A contractor needs an owner.", nameof(ownerUserId));

        OwnerUserId = ownerUserId;
        Version = version;
        Name = string.Empty;
        Governorate = string.Empty;
        Phone = string.Empty;
    }

    public Guid OwnerUserId { get; }

    public long Version { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public string Governorate { get; private set; }

    public string? District { get; private set; }

    public ContractorSpecialty Specialty { get; private set; }

    public string Phone { get; private set; }

    /// <summary>Somebody with this profile's account entered a code that was sent to <see cref="Phone"/> (ADR-0195).</summary>
    public bool PhoneConfirmedByCode { get; private set; }

    public bool IsPublished { get; private set; }

    /// <summary>Why moderators took the profile down (ADR-0194); <see langword="null"/> unless they did.</summary>
    public string? SuspensionReason { get; private set; }

    /// <summary>Whether visitors could ever see it. Only the first publication can wait for moderators.</summary>
    public bool WasPublished { get; private set; }

    /// <summary>Why moderators did not agree to publish the draft; <see langword="null"/> once it is sent again.</summary>
    public string? RejectionReason { get; private set; }

    /// <summary>Whether the draft waits for moderators before its first publication (ADR-0202).</summary>
    public bool IsAwaitingApproval => ReviewRequestedAt is not null && SuspensionReason is null;

    /// <summary>
    /// When the owner sent the draft to moderators, or said that the suspended profile is corrected;
    /// <see langword="null"/> unless it waits for an answer.
    /// </summary>
    public DateTimeOffset? ReviewRequestedAt { get; private set; }

    /// <summary>What its owner changed after publication and no moderator has seen yet (ADR-0208).</summary>
    public ProfileChanges? Changes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Contractor Create(
        Guid id,
        Guid ownerUserId,
        string name,
        string? description,
        string governorate,
        string? district,
        ContractorSpecialty specialty,
        string phone,
        DateTimeOffset createdAt)
    {
        var contractor = new Contractor(id, ownerUserId, 1) { CreatedAt = createdAt };
        contractor.SetDetails(name, description, governorate, district, specialty, phone);
        return contractor;
    }

    public static Contractor Restore(
        Guid id,
        Guid ownerUserId,
        long version,
        string name,
        string? description,
        string governorate,
        string? district,
        ContractorSpecialty specialty,
        string phone,
        bool isPublished,
        DateTimeOffset createdAt,
        string? suspensionReason = null,
        DateTimeOffset? reviewRequestedAt = null,
        bool phoneConfirmedByCode = false,
        string? rejectionReason = null,
        bool wasPublished = false,
        ProfileChanges? changes = null)
    {
        var contractor = new Contractor(id, ownerUserId, version)
        {
            SuspensionReason = suspensionReason,
            ReviewRequestedAt = reviewRequestedAt,
            PhoneConfirmedByCode = phoneConfirmedByCode,
            RejectionReason = rejectionReason,
            WasPublished = wasPublished || isPublished || suspensionReason is not null,
            CreatedAt = createdAt,
            IsPublished = isPublished,
            Changes = changes,
        };
        contractor.SetDetailsUnchecked(name, description, governorate, district, specialty, phone);
        return contractor;
    }

    /// <param name="name">The name.</param>
    /// <param name="description">The description.</param>
    /// <param name="governorate">The governorate.</param>
    /// <param name="district">The district.</param>
    /// <param name="specialty">The specialty.</param>
    /// <param name="phone">The number that visitors call.</param>
    /// <param name="notedAt">The time, when moderators are to see what changed; <see langword="null"/> notes nothing.</param>
    public void Update(
        string name,
        string? description,
        string governorate,
        string? district,
        ContractorSpecialty specialty,
        string phone,
        DateTimeOffset? notedAt = null)
    {
        (string nameBefore, string? descriptionBefore, string phoneBefore) = (Name, Description, Phone);
        (string, string?) placeBefore = (Governorate, District);
        ContractorSpecialty specialtyBefore = Specialty;
        SetDetails(name, description, governorate, district, specialty, phone);
        PhoneConfirmedByCode &= Phone == phoneBefore;

        // Moderators see a draft and a suspended profile before visitors do.
        if (notedAt is not { } at || !WasPublished || SuspensionReason is not null)
            return;

        ProfileChange what =
            (Name == nameBefore ? ProfileChange.None : ProfileChange.Name) |
            (Description == descriptionBefore ? ProfileChange.None : ProfileChange.Description) |
            ((Governorate, District) == placeBefore ? ProfileChange.None : ProfileChange.Place) |
            (Specialty == specialtyBefore ? ProfileChange.None : ProfileChange.Specialty);
        Changes = ProfileChanges.Add(Changes, what, nameBefore, at);
    }

    /// <summary>The code sent to the profile's number was entered. It holds until the number changes.</summary>
    public void ConfirmPhone() => PhoneConfirmedByCode = true;

    public void Publish()
    {
        if (SuspensionReason is not null)
            throw new InvalidOperationException("Moderators took the profile down.");

        if (ReviewRequestedAt is not null)
            throw new InvalidOperationException("The profile waits for moderators.");

        MakePublic();
    }

    /// <summary>Sends the draft to moderators, who decide on its first publication.</summary>
    public void SubmitForReview(DateTimeOffset submittedAt)
    {
        if (WasPublished || ReviewRequestedAt is not null)
            throw new InvalidOperationException("Only a draft that was never published waits for moderators.");

        ReviewRequestedAt = submittedAt;
        RejectionReason = null;
    }

    /// <summary>The draft is taken back before moderators decide.</summary>
    public void WithdrawFromReview()
    {
        EnsureAwaitingApproval();
        ReviewRequestedAt = null;
    }

    /// <summary>Moderators agree, and the profile is published.</summary>
    public void Approve()
    {
        EnsureAwaitingApproval();
        ReviewRequestedAt = null;
        MakePublic();
    }

    /// <summary>Moderators do not agree. The profile is a draft again, and its owner reads why.</summary>
    public void Reject(string reason)
    {
        string kept = CheckedReason(reason);
        EnsureAwaitingApproval();
        ReviewRequestedAt = null;
        RejectionReason = kept;
    }

    private void MakePublic()
    {
        IsPublished = true;
        WasPublished = true;
        RejectionReason = null;
    }

    private void EnsureAwaitingApproval()
    {
        if (!IsAwaitingApproval)
            throw new InvalidOperationException("The profile does not wait for moderators.");
    }

    public void Unpublish() => IsPublished = false;

    /// <summary>Moderators take a published profile down. Its owner reads the reason and cannot publish it again.</summary>
    public void Suspend(string reason)
    {
        string kept = CheckedReason(reason);

        if (!IsPublished)
            throw new InvalidOperationException("The profile is not published.");

        IsPublished = false;
        SuspensionReason = kept;
        Changes = null;
    }

    /// <summary>The owner says that the profile is corrected. Asking again keeps the first request's time.</summary>
    public void RequestReview(DateTimeOffset requestedAt)
    {
        EnsureSuspended();
        ReviewRequestedAt ??= requestedAt;
    }

    /// <summary>Moderators looked again and keep the profile down, with what is still wrong. Any request is answered.</summary>
    public void KeepSuspended(string reason)
    {
        string kept = CheckedReason(reason);
        EnsureSuspended();
        SuspensionReason = kept;
        ReviewRequestedAt = null;
    }

    /// <summary>Moderators publish a profile again that they took down.</summary>
    public void Reinstate()
    {
        EnsureSuspended();
        SuspensionReason = null;
        ReviewRequestedAt = null;
        IsPublished = true;
    }

    private void EnsureSuspended()
    {
        if (SuspensionReason is null)
            throw new InvalidOperationException("Moderators did not take the profile down.");
    }

    private static string CheckedReason(string reason)
    {
        string? trimmed = reason?.Trim();
        if (trimmed is not { Length: > 0 and <= MaximumSuspensionReasonLength } || trimmed.Any(char.IsControl))
            throw new ArgumentException($"A reason of at most {MaximumSuspensionReasonLength} characters is required.", nameof(reason));

        return trimmed;
    }

    private void SetDetails(
        string name,
        string? description,
        string governorate,
        string? district,
        ContractorSpecialty specialty,
        string phone)
    {
        if (!Enum.IsDefined(specialty))
            throw new ArgumentException("Invalid specialty.", nameof(specialty));

        SetDetailsUnchecked(name, description, governorate, district, specialty, phone);
    }

    private void SetDetailsUnchecked(
        string name,
        string? description,
        string governorate,
        string? district,
        ContractorSpecialty specialty,
        string phone)
    {
        string trimmedName = name?.Trim() ?? throw new ArgumentNullException(nameof(name));
        if (trimmedName.Length < MinimumNameLength || trimmedName.Length > MaximumNameLength)
            throw new ArgumentException($"Name must be {MinimumNameLength}-{MaximumNameLength} characters.", nameof(name));
        if (trimmedName.Any(char.IsControl))
            throw new ArgumentException("Name contains control characters.", nameof(name));

        string trimmedPhone = phone?.Trim() ?? throw new ArgumentNullException(nameof(phone));
        if (trimmedPhone.Length is 0 or > MaximumPhoneLength)
            throw new ArgumentException("Phone is required and must be at most 20 characters.", nameof(phone));

        string trimmedGov = governorate?.Trim() ?? throw new ArgumentNullException(nameof(governorate));
        if (trimmedGov.Length == 0)
            throw new ArgumentException("Governorate is required.", nameof(governorate));

        string? trimmedDescription = description?.Trim();
        if (trimmedDescription is { Length: > MaximumDescriptionLength })
            throw new ArgumentException($"Description exceeds {MaximumDescriptionLength} characters.", nameof(description));
        if (trimmedDescription is { Length: > 0 } && trimmedDescription.Any(c => char.IsControl(c) && c is not '\n' and not '\r'))
            throw new ArgumentException("Description contains control characters.", nameof(description));

        Name = trimmedName;
        Description = string.IsNullOrEmpty(trimmedDescription) ? null : trimmedDescription;
        Governorate = trimmedGov;
        District = district?.Trim() is { Length: > 0 } d ? d : null;
        Specialty = specialty;
        Phone = trimmedPhone;
    }

    /// <summary>Takes the version its changes were stored under, so that the next change can build on it.</summary>
    public void SavedAs(long version)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(version, Version);
        Version = version;
    }
}
