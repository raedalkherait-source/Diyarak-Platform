using System.Globalization;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using MarketListing = Diyarak.Market.Listing.Listing;
using MarketProperty = Diyarak.Market.Property.Property;

namespace Diyarak.Market.Application.Moderation;

public static class ModerationErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("market.moderation.invalid_request", "The moderation request is invalid.");

    public static Error ListingNotFound { get; } =
        Error.NotFound("market.moderation.listing_not_found", "The Listing does not exist.");

    public static Error InvalidTransition { get; } =
        Error.Conflict("market.moderation.invalid_transition", "The Listing's current status does not allow this action.");

    public static Error ConcurrentModification { get; } =
        Error.Conflict("market.moderation.concurrent_modification", "The Listing changed while the action was being applied.");

    public static Error FeaturedTimeUndecided { get; } =
        Error.Conflict("market.moderation.featured_time_undecided", "Paid featured time passed during the suspension; say whether it is given back.");

    public static Error TooManyReports { get; } =
        Error.Conflict("market.moderation.too_many_reports", "This Listing has already been reported many times recently.");
}

/// <summary>Lets any visitor report a publicly visible listing.</summary>
public sealed class ReportListingUseCase(
    IMarketListingRepository listings,
    IListingReportRepository reports,
    TimeProvider timeProvider)
{
    /// <summary>Caps stored reports per listing per hour so a single listing cannot flood the queue.</summary>
    public const int MaximumReportsPerListingPerHour = 20;

    public async Task<Result<Guid>> ExecuteAsync(
        Guid listingId,
        ListingReportReason reason,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty || !Enum.IsDefined(reason) || comment is { Length: > ListingReport.MaximumCommentLength })
            return Result.Failure<Guid>(ModerationErrors.InvalidRequest);

        MarketListing? listing = await listings.FindByIdAsync(listingId, cancellationToken);

        if (listing is not { IsPubliclyVisible: true })
            return Result.Failure<Guid>(ModerationErrors.ListingNotFound);

        DateTimeOffset now = timeProvider.GetUtcNow();

        if (await reports.CountRecentAsync(listingId, now.AddHours(-1), cancellationToken) >= MaximumReportsPerListingPerHour)
            return Result.Failure<Guid>(ModerationErrors.TooManyReports);

        var report = new ListingReport(Guid.NewGuid(), listingId, reason, comment, now);
        await reports.AddAsync(report, cancellationToken);
        return Result.Success(report.Id);
    }
}

public sealed record ModerationQueueItem(
    MarketListing Listing,
    IReadOnlyList<ListingReport> OpenReports);

/// <summary>Open reports grouped by listing, oldest report first.</summary>
public sealed class ListModerationQueueUseCase(
    IMarketListingRepository listings,
    IListingReportRepository reports)
{
    public const int MaximumReportsScanned = 500;

    public async Task<IReadOnlyList<ModerationQueueItem>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ListingReport> open = await reports.ListOpenAsync(0, MaximumReportsScanned, cancellationToken);
        IGrouping<Guid, ListingReport>[] groups = [.. open.GroupBy(report => report.ListingId)];

        // One batched lookup instead of one query per reported listing.
        IReadOnlyDictionary<Guid, MarketListing> found =
            await listings.FindByIdsAsync([.. groups.Select(group => group.Key)], cancellationToken);

        var items = new List<ModerationQueueItem>(groups.Length);
        foreach (IGrouping<Guid, ListingReport> group in groups)
        {
            if (found.TryGetValue(group.Key, out MarketListing? listing))
                items.Add(new ModerationQueueItem(listing, [.. group]));
        }

        return items;
    }
}

public sealed class ListSuspendedListingsUseCase(IListingModerationQuery query)
{
    public Task<IReadOnlyList<MarketListing>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        query.ListByStatusAsync(ListingStatus.Suspended, 0, 200, cancellationToken);
}

/// <summary>Listings waiting for review before their first publication, longest waiting first (ADR-0108).</summary>
public sealed class ListPendingReviewListingsUseCase(IListingModerationQuery query)
{
    public Task<IReadOnlyList<MarketListing>> ExecuteAsync(CancellationToken cancellationToken = default) =>
        query.ListByStatusAsync(ListingStatus.PendingReview, 0, 200, cancellationToken);
}

/// <summary>Everything a moderator needs to decide on a listing in any status (ADR-0091).</summary>
/// <param name="Listing">The listing as it is now, including edits made after a suspension.</param>
/// <param name="Property">The property it advertises, or null if it no longer exists.</param>
/// <param name="Photos">Its photos in display order.</param>
/// <param name="OpenReports">Reports not yet resolved.</param>
/// <param name="History">The latest moderator decisions about it, newest first.</param>
/// <param name="Changes">What its owner changed after publication and nobody has looked at (ADR-0204), or null.</param>
/// <param name="FeaturedTimePassed">Paid featured time that passed while it has been suspended (ADR-0274), or zero.</param>
/// <param name="PublisherUsesStoppedNumber">Whether a stopped account had the number of its publisher (ADR-0311).</param>
/// <param name="Copies">Listings of other accounts with the same photos (ADR-0313).</param>
/// <param name="StoppedPhotos">Stopped accounts that had the same photos.</param>
/// <param name="OwnCopies">Other listings of its publisher with the same photos (ADR-0319).</param>
public sealed record ModerationListingDetail(
    MarketListing Listing,
    MarketProperty? Property,
    IReadOnlyList<ListingPhoto> Photos,
    IReadOnlyList<ListingReport> OpenReports,
    IReadOnlyList<ModerationLogItem> History,
    ListingChanges? Changes,
    TimeSpan FeaturedTimePassed,
    bool PublisherUsesStoppedNumber,
    IReadOnlyList<PhotoCopy> Copies,
    IReadOnlyList<StoppedPhotoUse> StoppedPhotos,
    IReadOnlyList<OwnPhotoCopy> OwnCopies);

public sealed class GetListingForModerationUseCase(
    IMarketListingRepository listings,
    IListingReportRepository reports,
    IMarketPropertyRepository properties,
    IListingPhotoRepository photos,
    IModerationLog log,
    IListingChangeStore changes,
    IListingPromotionStore promotions,
    TimeProvider timeProvider,
    IPublishingStopStore? stops = null,
    IPhotoCopyStore? copies = null)
{
    public const int HistoryLimit = 20;

    public const int CopiesLimit = 10;

    public async Task<Result<ModerationListingDetail>> ExecuteAsync(Guid listingId, CancellationToken cancellationToken = default)
    {
        MarketListing? listing = listingId == Guid.Empty ? null : await listings.FindByIdAsync(listingId, cancellationToken);
        if (listing is null)
            return Result.Failure<ModerationListingDetail>(ModerationErrors.ListingNotFound);

        MarketProperty? property = await properties.FindByIdAsync(listing.SubjectReference.SubjectId, cancellationToken);
        IReadOnlyList<ListingPhoto> listingPhotos = await photos.ListByListingAsync(listingId, cancellationToken);

        return Result.Success(new ModerationListingDetail(
            listing,
            property,
            [.. listingPhotos.OrderBy(photo => photo.Position)],
            await reports.ListOpenByListingAsync(listingId, cancellationToken),
            await log.ListForSubjectAsync(ModerationLogSubject.Listing, listingId, HistoryLimit, cancellationToken),
            await changes.FindAsync(listingId, cancellationToken),
            listing.Status == ListingStatus.Suspended
                ? await FeaturedTime.FindPassedAsync(log, promotions, listingId, timeProvider.GetUtcNow(), cancellationToken)
                : TimeSpan.Zero,
            stops is not null && await stops.UsesStoppedNumberAsync(listing.PublisherUserId, cancellationToken),
            copies is null ? [] : await copies.ListCopiesAsync(listingId, CopiesLimit, cancellationToken),
            copies is null ? [] : await copies.ListStoppedAsync([listingId], cancellationToken),
            copies is null ? [] : [.. (await copies.ListOwnAsync([listingId], cancellationToken: cancellationToken)).Take(CopiesLimit)]));
    }
}

public enum ModerationAction
{
    Suspend = 1,
    Reinstate = 2,
    DismissReports = 3,

    /// <summary>Keeps a suspended listing hidden with a new note, answering any review request (ADR-0093).</summary>
    KeepSuspended = 4,

    /// <summary>Publishes a listing waiting for review before publication (ADR-0108).</summary>
    Approve = 5,

    /// <summary>Returns a listing waiting for review to Draft, with a note for the publisher (ADR-0108).</summary>
    Reject = 6,
}

/// <summary>Applies a moderator decision to a listing and resolves its open reports.</summary>
public sealed class ModerateListingUseCase(
    IMarketListingRepository listings,
    IListingReportRepository reports,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider,
    IListingChangeStore changes,
    IListingPromotionStore promotions,
    IPublishingStopStore? stops = null)
{
    /// <summary>Applies the decision.</summary>
    /// <param name="listingId">The listing.</param>
    /// <param name="moderatorUserId">Who decides.</param>
    /// <param name="action">The decision.</param>
    /// <param name="note">The reason, where the decision needs one.</param>
    /// <param name="returnFeaturedTime">
    /// For reinstating: whether the paid featured time that passed during the suspension is given back, because the suspension
    /// was a mistake (ADR-0274). When such time passed, it has to be said.
    /// </param>
    /// <param name="tellOwner">Not when the owner hears of a decision about the whole account (ADR-0310).</param>
    /// <param name="asPaused">For reinstating: whether the owner had paused it, so that it is not public again (ADR-0321).</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public async Task<Result> ExecuteAsync(
        Guid listingId,
        Guid moderatorUserId,
        ModerationAction action,
        string? note = null,
        bool? returnFeaturedTime = null,
        bool tellOwner = true,
        bool asPaused = false,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty ||
            moderatorUserId == Guid.Empty ||
            !Enum.IsDefined(action) ||
            (RequiresNote(action) &&
             (string.IsNullOrWhiteSpace(note) || note.Trim().Length > MarketListing.MaximumModerationNoteLength)))
        {
            return Result.Failure(ModerationErrors.InvalidRequest);
        }

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                MarketListing? listing = await listings.FindByIdAsync(listingId, token);
                if (listing is null)
                    return Result.Failure(ModerationErrors.ListingNotFound);

                if (action is ModerationAction.Approve or ModerationAction.Reinstate && stops is not null &&
                    await stops.FindAsync(listing.PublisherUserId, token) is not null)
                {
                    return Result.Failure(PublishingStopErrors.OwnerStopped);
                }

                IReadOnlyList<ListingReport> open = await reports.ListOpenByListingAsync(listingId, token);
                DateTimeOffset now = timeProvider.GetUtcNow();

                if (action == ModerationAction.DismissReports)
                {
                    foreach (ListingReport report in open)
                        report.Resolve(ListingReportResolution.Dismissed, moderatorUserId, now);

                    await reports.SaveResolutionsAsync(open, token);
                    await log.AppendAsync(
                        ModerationLogEntries.Create(now, moderatorUserId, ModerationLogAction.ListingReportsDismissed, ModerationLogSubject.Listing, listingId, details: ReportCount(open)),
                        token);
                    return Result.Success();
                }

                TimeSpan passed = action == ModerationAction.Reinstate && listing.Status == ListingStatus.Suspended
                    ? await FeaturedTime.FindPassedAsync(log, promotions, listingId, now, token)
                    : TimeSpan.Zero;
                if (passed > TimeSpan.Zero && returnFeaturedTime is null)
                    return Result.Failure(ModerationErrors.FeaturedTimeUndecided);

                bool givesBack = passed > TimeSpan.Zero && returnFeaturedTime == true;
                long expectedVersion = listing.Version;

                try
                {
                    switch (action)
                    {
                        case ModerationAction.Suspend:
                            listing.Suspend(note!);
                            break;
                        case ModerationAction.KeepSuspended:
                            listing.KeepSuspended(note!);
                            break;
                        case ModerationAction.Approve:
                            listing.Approve(now);
                            break;
                        case ModerationAction.Reject:
                            listing.Reject(note!);
                            break;
                        default:
                            listing.Reinstate(now);
                            if (asPaused)
                                listing.Pause();
                            break;
                    }
                }
                catch (InvalidOperationException)
                {
                    return Result.Failure(ModerationErrors.InvalidTransition);
                }

                if (!await listings.TrySaveAsync(listing, expectedVersion, token))
                    return Result.Failure(ModerationErrors.ConcurrentModification);

                if (action == ModerationAction.Suspend)
                {
                    foreach (ListingReport report in open)
                        report.Resolve(ListingReportResolution.ListingSuspended, moderatorUserId, now);

                    await reports.SaveResolutionsAsync(open, token);
                    await changes.ForgetAsync(listingId, null, token);
                    await log.AppendAsync(
                        ModerationLogEntries.Create(now, moderatorUserId, ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, listingId, note, ReportCount(open)),
                        token);
                }
                else
                {
                    if (givesBack)
                        await promotions.GiveBackAsync(listingId, passed, now, token);

                    // Notes are recorded as the publisher saw them; approving and reinstating have none.
                    await log.AppendAsync(
                        ModerationLogEntries.Create(now, moderatorUserId, LogActionFor(action), ModerationLogSubject.Listing, listingId, RequiresNote(action) ? note : null, givesBack ? FeaturedHours(passed) : null),
                        token);
                }

                // The publisher hears of the decision later, from the notice worker (ADR-0094).
                if (tellOwner)
                    await notices.RecordAsync(listingId, NoticeFor(action), now, token);
                return Result.Success();
            },
            cancellationToken);
    }

    private static bool RequiresNote(ModerationAction action) =>
        action is ModerationAction.Suspend or ModerationAction.KeepSuspended or ModerationAction.Reject;

    private static ModerationLogAction LogActionFor(ModerationAction action) => action switch
    {
        ModerationAction.KeepSuspended => ModerationLogAction.ListingKeptSuspended,
        ModerationAction.Approve => ModerationLogAction.ListingApproved,
        ModerationAction.Reject => ModerationLogAction.ListingRejected,
        _ => ModerationLogAction.ListingReinstated,
    };

    private static OwnerNoticeKind NoticeFor(ModerationAction action) => action switch
    {
        ModerationAction.Suspend => OwnerNoticeKind.ListingSuspended,
        ModerationAction.KeepSuspended => OwnerNoticeKind.ListingKeptSuspended,
        ModerationAction.Approve => OwnerNoticeKind.ListingApproved,
        ModerationAction.Reject => OwnerNoticeKind.ListingRejected,
        _ => OwnerNoticeKind.ListingReinstated,
    };

    private static string FeaturedHours(TimeSpan passed) =>
        string.Create(CultureInfo.InvariantCulture, $"featuredHoursReturned={(int)passed.TotalHours}");

    private static string ReportCount(IReadOnlyList<ListingReport> resolved) =>
        string.Create(CultureInfo.InvariantCulture, $"resolvedReports={resolved.Count}");
}

/// <summary>
/// The publisher of a suspended listing says it is fixed, which puts it first in the moderators'
/// suspended list (ADR-0093). Asking again keeps the first request's time.
/// </summary>
public sealed class RequestListingReviewUseCase(
    IMarketListingRepository listings,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(Guid listingId, Guid actorUserId, CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty || actorUserId == Guid.Empty)
            return Result.Failure(ModerationErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                MarketListing? listing = await listings.FindByIdAsync(listingId, token);

                // Missing and non-owned Listings are indistinguishable (ADR-0023).
                if (listing is null || listing.PublisherUserId != actorUserId)
                    return Result.Failure(ModerationErrors.ListingNotFound);

                if (listing.ReviewRequestedAt is not null)
                    return Result.Success();

                long expectedVersion = listing.Version;
                try
                {
                    listing.RequestReview(timeProvider.GetUtcNow());
                }
                catch (InvalidOperationException)
                {
                    return Result.Failure(ModerationErrors.InvalidTransition);
                }

                return await listings.TrySaveAsync(listing, expectedVersion, token)
                    ? Result.Success()
                    : Result.Failure(ModerationErrors.ConcurrentModification);
            },
            cancellationToken);
    }
}
