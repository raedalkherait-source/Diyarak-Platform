namespace Diyarak.Market.Application.Moderation;

/// <summary>Which listings wait for a moderator before their first publication (ADR-0108).</summary>
public enum ReviewBeforePublicationMode
{
    /// <summary>Every ready draft is published at once, as before.</summary>
    Off = 0,

    /// <summary>
    /// Publishers none of whose listings was ever published wait for a moderator; after one is
    /// approved, their later listings are published at once.
    /// </summary>
    NewPublishers = 1,

    /// <summary>Every listing waits for a moderator before its first publication.</summary>
    All = 2,
}

/// <summary>Whether a publisher has had a listing published before, in any status since.</summary>
public interface IPublicationHistory
{
    public Task<bool> HasPublishedAsync(Guid publisherUserId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Decides whether publishing a draft sends it to the moderators instead (ADR-0108). With <c>stops</c>, it does in every mode
/// for an account with the number of a stopped one (ADR-0311); with <c>copies</c>, for a listing with photos of one (ADR-0313), or of a
/// listing of the same account that moderators took down (ADR-0319).
/// </summary>
public sealed class ReviewBeforePublicationPolicy(ReviewBeforePublicationMode mode, IPublicationHistory history, IPublishingStopStore? stops = null, IPhotoCopyStore? copies = null)
{
    public ReviewBeforePublicationMode Mode { get; } = Enum.IsDefined(mode)
        ? mode
        : throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported review mode.");

    /// <param name="publisherUserId">The publisher.</param>
    /// <param name="listingId">The draft, when it is about one.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    public async Task<bool> RequiresReviewAsync(Guid publisherUserId, Guid? listingId = null, CancellationToken cancellationToken = default) =>
        Mode == ReviewBeforePublicationMode.All ||
        (Mode == ReviewBeforePublicationMode.NewPublishers && !await history.HasPublishedAsync(publisherUserId, cancellationToken)) ||
        (stops is not null && await stops.UsesStoppedNumberAsync(publisherUserId, cancellationToken)) ||
        (copies is not null && listingId is { } draft && (
            (await copies.ListStoppedAsync([draft], cancellationToken)).Count > 0 ||
            (await copies.ListOwnAsync([draft], onlyTakenDown: true, cancellationToken)).Count > 0));
}
