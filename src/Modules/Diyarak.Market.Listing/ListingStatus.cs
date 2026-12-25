namespace Diyarak.Market.Listing;

public enum ListingStatus
{
    Draft = 1,
    Published = 2,

    /// <summary>Temporarily hidden by the publisher; can be resumed.</summary>
    Paused = 3,

    /// <summary>Permanently ended (sold, rented or withdrawn); read-only.</summary>
    Closed = 4,

    /// <summary>Hidden by a moderator; the publisher may edit or withdraw it but not resume it.</summary>
    Suspended = 5,

    /// <summary>
    /// Waiting for a moderator before its first publication (ADR-0108); not public. Approval publishes
    /// it, rejection returns it to Draft with a note.
    /// </summary>
    PendingReview = 6,
}
