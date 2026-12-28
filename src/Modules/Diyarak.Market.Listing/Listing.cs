using Diyarak.Platform.SharedKernel;
using PlatformListing = Diyarak.Platform.Listing;

namespace Diyarak.Market.Listing;

public sealed class Listing : AggregateRoot<Guid>
{
    public const long InitialVersion = 1;

    public Listing(
        Guid id,
        Guid publisherUserId,
        PlatformListing.ListingSubjectReference subjectReference)
        : this(id, publisherUserId, subjectReference, version: InitialVersion)
    {
    }

    private Listing(
        Guid id,
        Guid publisherUserId,
        PlatformListing.ListingSubjectReference subjectReference,
        long version)
        : base(id)
    {
        if (publisherUserId == Guid.Empty)
            throw new ArgumentException(
                "Publisher user identifier cannot be empty.",
                nameof(publisherUserId));

        ArgumentNullException.ThrowIfNull(subjectReference);

        if (version <= 0)
            throw new ArgumentOutOfRangeException(
                nameof(version),
                version,
                "Listing version must be positive.");

        if (subjectReference.SubjectType != MarketListingSubjectTypes.Property)
            throw new ArgumentException(
                "Unsupported Market listing subject type.",
                nameof(subjectReference));

        PublisherUserId = publisherUserId;
        SubjectReference = subjectReference;
        Version = version;
        Status = ListingStatus.Draft;
    }

    public Guid PublisherUserId { get; }

    public PlatformListing.ListingSubjectReference SubjectReference { get; }

    public long Version { get; }

    public ListingStatus Status { get; private set; }

    /// <summary>When the Listing was first published; <c>null</c> for drafts.</summary>
    public DateTimeOffset? PublishedAt { get; private set; }

    public ListingContext? Context { get; private set; }

    public ListingHeadline? Headline { get; private set; }

    /// <summary>In the publisher's own words; <c>null</c> when they wrote nothing (ADR-0218).</summary>
    public ListingDescription? Description { get; private set; }

    public ListingPrice? Price { get; private set; }

    public ListingAvailableFromDate? AvailableFromDate { get; private set; }

    public ListingContactOptions? Contact { get; private set; }

    public ListingClosureReason? ClosureReason { get; private set; }

    /// <summary>
    /// When the publisher closed the listing. <c>null</c> while it is not closed, and for listings
    /// closed before this was recorded (ADR-0113).
    /// </summary>
    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>For how long everyone may see that a listing was sold or rented (ADR-0113).</summary>
    public static TimeSpan PublicClosurePeriod { get; } = TimeSpan.FromDays(90);

    /// <summary>
    /// Until when everyone may see that the listing was sold or rented (ADR-0113). <c>null</c> when
    /// nobody may: it is not closed, its publisher withdrew it, or it was closed before the time was
    /// recorded, when publishers were told that visitors would see nothing.
    /// </summary>
    public DateTimeOffset? ClosurePublicUntil =>
        ClosureReason is ListingClosureReason.Sold or ListingClosureReason.Rented
            ? ClosedAt + PublicClosurePeriod
            : null;

    public bool IsClosurePublicAt(DateTimeOffset now) => now < ClosurePublicUntil;

    public const int MaximumModerationNoteLength = 500;

    /// <summary>
    /// Why a moderator suspended the listing, or refused to publish a draft (ADR-0108); shown to the
    /// publisher. Only set while <see cref="ListingStatus.Suspended"/>, or on a rejected
    /// <see cref="ListingStatus.Draft"/> until it is sent again.
    /// </summary>
    public string? ModerationNote { get; private set; }

    /// <summary>
    /// Since when the listing waits for a moderator: the publisher said a suspended listing is fixed
    /// (ADR-0093), or sent a draft for review before publication (ADR-0108). Only set while
    /// <see cref="ListingStatus.Suspended"/> or <see cref="ListingStatus.PendingReview"/>.
    /// </summary>
    public DateTimeOffset? ReviewRequestedAt { get; private set; }

    /// <summary>
    /// When the publisher last showed the listing is still available (ADR-0110): its publication or
    /// approval, an edit, resuming or reinstating it, or confirming it. Stale listings are paused once
    /// this is old enough. <c>null</c> until the listing is first published.
    /// </summary>
    public DateTimeOffset? ConfirmedAt { get; private set; }

    /// <summary>
    /// When the listing was paused because nobody confirmed it in time (ADR-0110). Only set while
    /// <see cref="ListingStatus.Paused"/>; resuming, suspending or closing it clears it.
    /// </summary>
    public DateTimeOffset? ExpiredAt { get; private set; }

    /// <summary>
    /// When Diyarak asked the publisher to confirm the listing is still available, at least a week
    /// before pausing it (ADR-0110). Only set while <see cref="ListingStatus.Published"/>: confirming
    /// the listing clears it, and so does leaving Published.
    /// </summary>
    public DateTimeOffset? ConfirmationRequestedAt { get; private set; }

    /// <summary>Publication data and photos can change in every status except <see cref="ListingStatus.Closed"/>.</summary>
    public bool IsEditable => Status != ListingStatus.Closed;

    public bool IsPubliclyVisible => Status == ListingStatus.Published;

    public static Listing Restore(
        Guid id,
        Guid publisherUserId,
        PlatformListing.ListingSubjectReference subjectReference,
        long version) =>
        new(id, publisherUserId, subjectReference, version);

    public void SetContext(ListingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        EnsureEditable();

        Context = context;
        KeepRentPeriodForRents();
    }

    public void SetHeadline(ListingHeadline headline)
    {
        ArgumentNullException.ThrowIfNull(headline);
        EnsureEditable();

        Headline = headline;
    }

    /// <param name="description">The text; <c>null</c> removes it.</param>
    public void SetDescription(ListingDescription? description)
    {
        EnsureEditable();

        Description = description;
    }

    public void SetPrice(ListingPrice price)
    {
        ArgumentNullException.ThrowIfNull(price);
        EnsureEditable();

        Price = price;
        KeepRentPeriodForRents();
    }

    /// <summary>A sale has no period, also when a listing for rent becomes one for sale.</summary>
    private void KeepRentPeriodForRents()
    {
        if (Context?.TransactionIntent == TransactionIntent.Sell)
            Price = Price?.WithoutRentPeriod();
    }

    public void SetAvailableFromDate(ListingAvailableFromDate availableFromDate)
    {
        ArgumentNullException.ThrowIfNull(availableFromDate);
        EnsureEditable();

        AvailableFromDate = availableFromDate;
    }

    public void ClearAvailableFromDate()
    {
        EnsureEditable();

        AvailableFromDate = null;
    }

    public void SetContact(ListingContactOptions contact)
    {
        ArgumentNullException.ThrowIfNull(contact);
        EnsureEditable();

        Contact = contact;
    }

    public void ClearContact()
    {
        EnsureEditable();

        Contact = null;
    }

    /// <param name="publishedAt">
    /// The publication time. Supplied by the application layer; <c>null</c> only when rehydrating
    /// rows that predate publication timestamps.
    /// </param>
    public void Publish(DateTimeOffset? publishedAt = null)
    {
        if (Status != ListingStatus.Draft)
            throw new InvalidOperationException(
                "Only a Draft listing can be published.");

        EnsureReadyForPublication();

        Status = ListingStatus.Published;
        PublishedAt = publishedAt;
        ConfirmedAt = publishedAt;
        ModerationNote = null;
    }

    /// <summary>
    /// Sends a Draft to the moderators instead of publishing it (ADR-0108). It stays hidden, and
    /// editable, until a moderator approves or rejects it; an earlier rejection note is cleared.
    /// </summary>
    public void SubmitForReview(DateTimeOffset submittedAt)
    {
        if (Status != ListingStatus.Draft)
            throw new InvalidOperationException(
                "Only a Draft listing can be sent for review before publication.");

        EnsureReadyForPublication();

        Status = ListingStatus.PendingReview;
        ModerationNote = null;
        ReviewRequestedAt = submittedAt;
    }

    /// <summary>A moderator approves a listing waiting for review; it is published now.</summary>
    public void Approve(DateTimeOffset publishedAt)
    {
        if (Status != ListingStatus.PendingReview)
            throw new InvalidOperationException(
                "Only a listing waiting for review can be approved.");

        Status = ListingStatus.Published;
        PublishedAt = publishedAt;
        ConfirmedAt = publishedAt;
        ReviewRequestedAt = null;
    }

    /// <summary>
    /// A moderator refuses to publish a listing waiting for review. It returns to Draft with a note
    /// telling the publisher what to fix before sending it again.
    /// </summary>
    public void Reject(string note)
    {
        string trimmed = NormalizeModerationNote(note);

        if (Status != ListingStatus.PendingReview)
            throw new InvalidOperationException(
                "Only a listing waiting for review can be rejected.");

        Status = ListingStatus.Draft;
        ModerationNote = trimmed;
        ReviewRequestedAt = null;
    }

    /// <summary>
    /// The publisher takes back a listing waiting for review (ADR-0109). It returns to Draft, where it
    /// can be edited, sent again or deleted.
    /// </summary>
    public void WithdrawFromReview()
    {
        if (Status != ListingStatus.PendingReview)
            throw new InvalidOperationException(
                "Only a listing waiting for review can be withdrawn from review.");

        Status = ListingStatus.Draft;
        ReviewRequestedAt = null;
    }

    /// <summary>Hides a Published listing temporarily.</summary>
    public void Pause()
    {
        if (Status != ListingStatus.Published)
            throw new InvalidOperationException(
                "Only a Published listing can be paused.");

        Status = ListingStatus.Paused;
        ConfirmationRequestedAt = null;
    }

    /// <summary>
    /// Makes a Paused listing public again, including one paused because nobody confirmed it.
    /// </summary>
    /// <param name="resumedAt">
    /// When the publisher resumed it, which also confirms it is still available (ADR-0110);
    /// <c>null</c> keeps the last confirmation.
    /// </param>
    public void Resume(DateTimeOffset? resumedAt = null)
    {
        if (Status != ListingStatus.Paused)
            throw new InvalidOperationException(
                "Only a Paused listing can be resumed.");

        Status = ListingStatus.Published;
        ExpiredAt = null;
        ConfirmedAt = resumedAt ?? ConfirmedAt;
    }

    /// <summary>
    /// The publisher confirms a Published listing is still available (ADR-0110), which also answers
    /// a request to confirm it.
    /// </summary>
    public void ConfirmAvailable(DateTimeOffset confirmedAt)
    {
        if (Status != ListingStatus.Published)
            throw new InvalidOperationException(
                "Only a Published listing can be confirmed as still available.");

        ConfirmedAt = confirmedAt;
        ConfirmationRequestedAt = null;
    }

    /// <summary>
    /// Diyarak asks the publisher to confirm a Published listing is still available (ADR-0110). Asking
    /// again replaces the earlier time.
    /// </summary>
    public void RequestConfirmation(DateTimeOffset requestedAt)
    {
        if (Status != ListingStatus.Published)
            throw new InvalidOperationException(
                "Only a Published listing can be asked to confirm it is still available.");

        ConfirmationRequestedAt = requestedAt;
    }

    /// <summary>
    /// Pauses a Published listing that nobody confirmed in time (ADR-0110). The publisher can resume
    /// it, or close it if the property is gone.
    /// </summary>
    public void Expire(DateTimeOffset expiredAt)
    {
        if (Status != ListingStatus.Published)
            throw new InvalidOperationException(
                "Only a Published listing can expire.");

        Status = ListingStatus.Paused;
        ExpiredAt = expiredAt;
        ConfirmationRequestedAt = null;
    }

    /// <summary>Hides a Published or Paused listing by moderator decision.</summary>
    public void Suspend(string note)
    {
        string trimmed = NormalizeModerationNote(note);

        if (Status is not (ListingStatus.Published or ListingStatus.Paused))
            throw new InvalidOperationException(
                "Only a Published or Paused listing can be suspended.");

        Status = ListingStatus.Suspended;
        ModerationNote = trimmed;
        ReviewRequestedAt = null;
        ExpiredAt = null;
        ConfirmationRequestedAt = null;
    }

    /// <summary>
    /// The publisher says the problem is fixed. Asking again keeps the first request's time, so it
    /// cannot move the listing ahead of others waiting for review.
    /// </summary>
    public void RequestReview(DateTimeOffset requestedAt)
    {
        if (Status != ListingStatus.Suspended)
            throw new InvalidOperationException(
                "Only a Suspended listing can be sent for review.");

        ReviewRequestedAt ??= requestedAt;
    }

    /// <summary>
    /// A moderator reviewed a suspended listing and keeps it hidden, with a new note telling the
    /// publisher what is still wrong; any review request is answered.
    /// </summary>
    public void KeepSuspended(string note)
    {
        string trimmed = NormalizeModerationNote(note);

        if (Status != ListingStatus.Suspended)
            throw new InvalidOperationException(
                "Only a Suspended listing can be kept suspended.");

        ModerationNote = trimmed;
        ReviewRequestedAt = null;
    }

    /// <summary>Lifts a moderator suspension and makes the listing public again.</summary>
    /// <param name="reinstatedAt">
    /// When, which restarts the confirmation period (ADR-0110), so a listing suspended for longer
    /// than it is not paused again at once; <c>null</c> keeps the last confirmation.
    /// </param>
    public void Reinstate(DateTimeOffset? reinstatedAt = null)
    {
        if (Status != ListingStatus.Suspended)
            throw new InvalidOperationException(
                "Only a Suspended listing can be reinstated.");

        Status = ListingStatus.Published;
        ModerationNote = null;
        ReviewRequestedAt = null;
        ConfirmedAt = reinstatedAt ?? ConfirmedAt;
    }

    /// <summary>
    /// Ends a Published, Paused or Suspended listing permanently. A Suspended one can only be withdrawn:
    /// everyone sees that a listing was sold or rented (ADR-0113), and a moderator hid this one.
    /// </summary>
    /// <param name="reason">Why.</param>
    /// <param name="closedAt">When; <c>null</c> for listings closed before this was recorded.</param>
    public void Close(ListingClosureReason reason, DateTimeOffset? closedAt = null)
    {
        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(
                nameof(reason),
                reason,
                "Unsupported closure reason.");
        }

        if (Status is not (ListingStatus.Published or ListingStatus.Paused or ListingStatus.Suspended))
            throw new InvalidOperationException(
                "Only a Published, Paused or Suspended listing can be closed.");

        if (Status == ListingStatus.Suspended && reason != ListingClosureReason.Withdrawn)
            throw new InvalidOperationException(
                "A Suspended listing can only be withdrawn.");

        Status = ListingStatus.Closed;
        ClosureReason = reason;
        ClosedAt = closedAt;
        ModerationNote = null;
        ReviewRequestedAt = null;
        ExpiredAt = null;
        ConfirmationRequestedAt = null;
    }

    private static string NormalizeModerationNote(string note)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(note);

        string trimmed = note.Trim();
        if (trimmed.Length > MaximumModerationNoteLength)
            throw new ArgumentException("Moderation note is too long.", nameof(note));

        return trimmed;
    }

    private void EnsureReadyForPublication()
    {
        if (Context is null || Headline is null || Price is null)
            throw new InvalidOperationException(
                "Listing is not ready for publication.");
    }

    private void EnsureEditable()
    {
        // Setters never clear required publication data, so editing a Published or Paused
        // listing cannot make it unready for publication.
        if (!IsEditable)
            throw new InvalidOperationException(
                "A Closed listing cannot be edited.");
    }
}
