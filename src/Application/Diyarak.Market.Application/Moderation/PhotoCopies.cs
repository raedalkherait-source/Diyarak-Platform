using Diyarak.Market.Listing;

namespace Diyarak.Market.Application.Moderation;

/// <summary>A listing of another account with the same photos as the one that moderators look at (ADR-0313).</summary>
/// <param name="ListingId">The other listing.</param>
/// <param name="Headline">Its headline.</param>
/// <param name="Status">Its status; drafts are not among them.</param>
/// <param name="PublisherUserId">Its publisher.</param>
/// <param name="PublisherStopped">Whether that account may publish nothing.</param>
/// <param name="Photos">How many photos of the listing looked at it has, too.</param>
public sealed record PhotoCopy(Guid ListingId, string? Headline, ListingStatus Status, Guid PublisherUserId, bool PublisherStopped, int Photos);

/// <summary>A listing with a photo that a stopped account had when it was stopped.</summary>
/// <param name="ListingId">The listing.</param>
/// <param name="StoppedUserId">The stopped account.</param>
/// <param name="StoppedEmail">The email address of that one.</param>
public sealed record StoppedPhotoUse(Guid ListingId, Guid StoppedUserId, string? StoppedEmail);

/// <summary>Another listing of the same account with the same photos (ADR-0319).</summary>
/// <param name="ListingId">The listing that was asked about.</param>
/// <param name="OtherId">The other one.</param>
/// <param name="Headline">Its headline.</param>
/// <param name="Status">Its status.</param>
/// <param name="TakenDown">Whether moderators took it down, also when its owner has withdrawn it since.</param>
/// <param name="Photos">How many photos of the listing asked about it has, too.</param>
public sealed record OwnPhotoCopy(Guid ListingId, Guid OtherId, string? Headline, ListingStatus Status, bool TakenDown, int Photos);

/// <summary>Finds photos that look the same, by their fingerprints (ADR-0313).</summary>
public interface IPhotoCopyStore
{
    /// <summary>
    /// How many of the 64 bits of two fingerprints may differ. Copies that were made smaller or compressed again differ in up to 6;
    /// photos of different homes hardly ever do.
    /// </summary>
    public const int MaximumDifference = 6;

    /// <summary>Those with the most photos first.</summary>
    public Task<IReadOnlyList<PhotoCopy>> ListCopiesAsync(Guid listingId, int limit, CancellationToken cancellationToken = default);

    /// <summary>Which of the listings have photos of accounts that are stopped now, other than their own publisher.</summary>
    public Task<IReadOnlyList<StoppedPhotoUse>> ListStoppedAsync(IReadOnlyCollection<Guid> listingIds, CancellationToken cancellationToken = default);

    /// <summary>
    /// Other listings of the same accounts with the same photos: those that moderators took down, and those for the same kind of offer
    /// that are published, paused or waiting for review. Those taken down first, then those with the most photos.
    /// </summary>
    /// <param name="listingIds">The listings that are asked about.</param>
    /// <param name="onlyTakenDown">Leaves out the others, which are many more.</param>
    /// <param name="cancellationToken">A token to cancel the operation.</param>
    public Task<IReadOnlyList<OwnPhotoCopy>> ListOwnAsync(IReadOnlyCollection<Guid> listingIds, bool onlyTakenDown = false, CancellationToken cancellationToken = default);

    /// <summary>Whether a listing has photos that moderators look at first: of a stopped account, or of a listing of the same account that they took down.</summary>
    public async Task<bool> HasPhotosToReviewAsync(Guid listingId, CancellationToken cancellationToken = default) =>
        (await ListStoppedAsync([listingId], cancellationToken)).Count > 0 ||
        (await ListOwnAsync([listingId], onlyTakenDown: true, cancellationToken)).Count > 0;
}
