using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

public enum ConstructionStatus
{
    Planned = 1,
    UnderConstruction = 2,
    NearCompletion = 3,
}

public sealed class OffPlanProject : AggregateRoot<Guid>
{
    public const int MinimumNameLength = 3;
    public const int MaximumNameLength = 120;
    public const int MaximumDescriptionLength = 4000;
    public const int MaximumDistrictLength = 100;
    public const int MaximumSuspensionReasonLength = 500;

    private OffPlanProject(Guid id, Guid agencyId, long version)
        : base(id)
    {
        if (agencyId == Guid.Empty)
            throw new ArgumentException("A project needs an agency.", nameof(agencyId));

        AgencyId = agencyId;
        Version = version;
        Name = string.Empty;
        Governorate = string.Empty;
        District = string.Empty;
    }

    public Guid AgencyId { get; }

    public long Version { get; private set; }

    public string Name { get; private set; }

    public string? Description { get; private set; }

    public string Governorate { get; private set; }

    public string District { get; private set; }

    public ConstructionStatus ConstructionStatus { get; private set; }

    public int TotalUnits { get; private set; }

    public decimal? MinPriceUsd { get; private set; }

    public decimal? MaxPriceUsd { get; private set; }

    public DateOnly? ExpectedCompletion { get; private set; }

    public bool IsPublished { get; private set; }

    /// <summary>Why moderators took the project down (ADR-0191); <see langword="null"/> unless they did.</summary>
    public string? SuspensionReason { get; private set; }

    /// <summary>Whether visitors could ever see it. Only the first publication can wait for moderators.</summary>
    public bool WasPublished { get; private set; }

    /// <summary>Why moderators did not agree to publish the draft; <see langword="null"/> once it is sent again.</summary>
    public string? RejectionReason { get; private set; }

    /// <summary>Whether the draft waits for moderators before its first publication (ADR-0193).</summary>
    public bool IsAwaitingApproval => ReviewRequestedAt is not null && SuspensionReason is null;

    /// <summary>
    /// When the agency sent the draft to moderators, or said that the suspended project is corrected;
    /// <see langword="null"/> unless it waits for an answer.
    /// </summary>
    public DateTimeOffset? ReviewRequestedAt { get; private set; }

    /// <summary>What its owner changed after publication and no moderator has seen yet (ADR-0208).</summary>
    public ProfileChanges? Changes { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static OffPlanProject Create(
        Guid id,
        Guid agencyId,
        string name,
        string? description,
        string governorate,
        string district,
        ConstructionStatus constructionStatus,
        int totalUnits,
        decimal? minPriceUsd,
        decimal? maxPriceUsd,
        DateOnly? expectedCompletion,
        DateTimeOffset now)
    {
        var project = new OffPlanProject(id, agencyId, 1) { CreatedAt = now };
        project.SetDetails(name, description, governorate, district, constructionStatus, totalUnits, minPriceUsd, maxPriceUsd, expectedCompletion);
        return project;
    }

    public static OffPlanProject Restore(
        Guid id,
        Guid agencyId,
        long version,
        string name,
        string? description,
        string governorate,
        string district,
        ConstructionStatus constructionStatus,
        int totalUnits,
        decimal? minPriceUsd,
        decimal? maxPriceUsd,
        DateOnly? expectedCompletion,
        bool isPublished,
        DateTimeOffset createdAt,
        string? suspensionReason = null,
        DateTimeOffset? reviewRequestedAt = null,
        string? rejectionReason = null,
        bool wasPublished = false,
        ProfileChanges? changes = null)
    {
        var project = new OffPlanProject(id, agencyId, version)
        {
            IsPublished = isPublished,
            SuspensionReason = suspensionReason,
            ReviewRequestedAt = reviewRequestedAt,
            RejectionReason = rejectionReason,
            WasPublished = wasPublished || isPublished || suspensionReason is not null,
            CreatedAt = createdAt,
            Changes = changes,
        };
        project.SetDetailsUnchecked(name, description, governorate, district, constructionStatus, totalUnits, minPriceUsd, maxPriceUsd, expectedCompletion);
        return project;
    }

    public void Update(
        string name,
        string? description,
        string governorate,
        string district,
        ConstructionStatus constructionStatus,
        int totalUnits,
        decimal? minPriceUsd,
        decimal? maxPriceUsd,
        DateOnly? expectedCompletion,
        DateTimeOffset? notedAt = null)
    {
        (string nameBefore, string? descriptionBefore) = (Name, Description);
        (string, string) placeBefore = (Governorate, District);
        SetDetails(name, description, governorate, district, constructionStatus, totalUnits, minPriceUsd, maxPriceUsd, expectedCompletion);

        // Moderators see a draft and a suspended project before visitors do. Prices, units and progress
        // change often and leave the project the same one.
        if (notedAt is not { } at || !WasPublished || SuspensionReason is not null)
            return;

        ProfileChange what =
            (Name == nameBefore ? ProfileChange.None : ProfileChange.Name) |
            (Description == descriptionBefore ? ProfileChange.None : ProfileChange.Description) |
            ((Governorate, District) == placeBefore ? ProfileChange.None : ProfileChange.Place);
        Changes = ProfileChanges.Add(Changes, what, nameBefore, at);
    }

    public void Publish()
    {
        if (IsPublished)
            throw new InvalidOperationException("The project is already published.");

        if (SuspensionReason is not null)
            throw new InvalidOperationException("Moderators took the project down.");

        if (ReviewRequestedAt is not null)
            throw new InvalidOperationException("The project waits for moderators.");

        MakePublic();
    }

    /// <summary>Sends the draft to moderators, who decide on its first publication.</summary>
    public void SubmitForReview(DateTimeOffset submittedAt)
    {
        if (IsPublished || WasPublished || ReviewRequestedAt is not null)
            throw new InvalidOperationException("Only a draft that was never published waits for moderators.");

        ReviewRequestedAt = submittedAt;
        RejectionReason = null;
    }

    /// <summary>The agency takes the draft back before moderators decide.</summary>
    public void WithdrawFromReview()
    {
        EnsureAwaitingApproval();
        ReviewRequestedAt = null;
    }

    /// <summary>Moderators agree, and the project is published.</summary>
    public void Approve()
    {
        EnsureAwaitingApproval();
        ReviewRequestedAt = null;
        MakePublic();
    }

    /// <summary>Moderators do not agree. The project is a draft again, and its agency reads why.</summary>
    public void Reject(string reason)
    {
        string kept = Required(reason, MaximumSuspensionReasonLength, nameof(reason));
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
            throw new InvalidOperationException("The project does not wait for moderators.");
    }

    public void Unpublish()
    {
        if (!IsPublished)
            throw new InvalidOperationException("The project is not published.");

        IsPublished = false;
    }

    /// <summary>Moderators take a published project down. Its agency reads the reason and cannot publish it again.</summary>
    public void Suspend(string reason)
    {
        string kept = Required(reason, MaximumSuspensionReasonLength, nameof(reason));

        if (!IsPublished)
            throw new InvalidOperationException("The project is not published.");

        IsPublished = false;
        SuspensionReason = kept;
        Changes = null;
    }

    /// <summary>
    /// The agency says that the project is corrected. Asking again keeps the first request's time, so it
    /// cannot move the project ahead of others.
    /// </summary>
    public void RequestReview(DateTimeOffset requestedAt)
    {
        if (SuspensionReason is null)
            throw new InvalidOperationException("Moderators did not take the project down.");

        ReviewRequestedAt ??= requestedAt;
    }

    /// <summary>Moderators looked again and keep the project down, with what is still wrong. Any request is answered.</summary>
    public void KeepSuspended(string reason)
    {
        string kept = Required(reason, MaximumSuspensionReasonLength, nameof(reason));

        if (SuspensionReason is null)
            throw new InvalidOperationException("Moderators did not take the project down.");

        SuspensionReason = kept;
        ReviewRequestedAt = null;
    }

    /// <summary>Moderators publish a project again that they took down.</summary>
    public void Reinstate()
    {
        if (SuspensionReason is null)
            throw new InvalidOperationException("Moderators did not take the project down.");

        SuspensionReason = null;
        ReviewRequestedAt = null;
        IsPublished = true;
    }

    private void SetDetails(
        string name,
        string? description,
        string governorate,
        string district,
        ConstructionStatus constructionStatus,
        int totalUnits,
        decimal? minPriceUsd,
        decimal? maxPriceUsd,
        DateOnly? expectedCompletion)
    {
        if (!Enum.IsDefined(constructionStatus))
            throw new ArgumentOutOfRangeException(nameof(constructionStatus));

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(totalUnits);

        if (minPriceUsd is not null && minPriceUsd <= 0)
            throw new ArgumentOutOfRangeException(nameof(minPriceUsd));
        if (maxPriceUsd is not null && maxPriceUsd <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxPriceUsd));
        if (minPriceUsd is not null && maxPriceUsd is not null && minPriceUsd > maxPriceUsd)
            throw new ArgumentException("Minimum price cannot exceed maximum price.", nameof(minPriceUsd));

        SetDetailsUnchecked(name, description, governorate, district, constructionStatus, totalUnits, minPriceUsd, maxPriceUsd, expectedCompletion);
    }

    private void SetDetailsUnchecked(
        string name,
        string? description,
        string governorate,
        string district,
        ConstructionStatus constructionStatus,
        int totalUnits,
        decimal? minPriceUsd,
        decimal? maxPriceUsd,
        DateOnly? expectedCompletion)
    {
        Name = Required(name, MaximumNameLength, nameof(name), MinimumNameLength);
        Description = Optional(description, MaximumDescriptionLength, nameof(description), allowLineBreaks: true);
        Governorate = Required(governorate, 40, nameof(governorate));
        District = Required(district, MaximumDistrictLength, nameof(district));
        ConstructionStatus = constructionStatus;
        TotalUnits = totalUnits;
        MinPriceUsd = minPriceUsd;
        MaxPriceUsd = maxPriceUsd;
        ExpectedCompletion = expectedCompletion;
    }

    private static string Required(string value, int maximum, string parameter, int minimum = 1) =>
        Optional(value, maximum, parameter) is { Length: var len } trimmed && len >= minimum
            ? trimmed
            : throw new ArgumentException($"A value of at least {minimum} characters is required.", parameter);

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
