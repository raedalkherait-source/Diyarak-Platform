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

/// <summary>Decides whether publishing a draft sends it to the moderators instead (ADR-0108).</summary>
public sealed class ReviewBeforePublicationPolicy(ReviewBeforePublicationMode mode, IPublicationHistory history)
{
    public ReviewBeforePublicationMode Mode { get; } = Enum.IsDefined(mode)
        ? mode
        : throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unsupported review mode.");

    public async Task<bool> RequiresReviewAsync(Guid publisherUserId, CancellationToken cancellationToken = default) => Mode switch
    {
        ReviewBeforePublicationMode.Off => false,
        ReviewBeforePublicationMode.All => true,
        _ => !await history.HasPublishedAsync(publisherUserId, cancellationToken),
    };
}
