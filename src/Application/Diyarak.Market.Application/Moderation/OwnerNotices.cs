using Diyarak.Market.Listing;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Moderation;

/// <summary>What a notice tells the publisher about a moderator's decision on their listing (ADR-0094).</summary>
public enum OwnerNoticeKind
{
    ListingSuspended = 1,
    ListingKeptSuspended = 2,
    ListingReinstated = 3,
}

/// <summary>How a notice was handled.</summary>
public enum OwnerNoticeOutcome
{
    /// <summary>Handed to the notifier; marked before sending, so a crash never sends it twice.</summary>
    Sent = 1,

    /// <summary>The publisher has no verified phone.</summary>
    Unreachable = 2,

    /// <summary>The listing changed since the decision, so the message would be wrong.</summary>
    Outdated = 3,

    /// <summary>Waited longer than the maximum age, e.g. while notices were turned off.</summary>
    Expired = 4,
}

/// <summary>A notice waiting to be sent.</summary>
public sealed record OwnerNotice(Guid Id, Guid ListingId, OwnerNoticeKind Kind, DateTimeOffset RecordedAt);

public static class OwnerNoticeRules
{
    /// <summary>
    /// The notice to keep waiting for a listing after a new decision, given the notice already waiting
    /// (if any); <c>null</c> means nothing is left to tell. The latest decision wins, except:
    /// <list type="bullet">
    /// <item>A waiting suspension absorbs keeping the listing suspended: the publisher has not heard of
    /// the suspension yet, and the listing page shows the latest note.</item>
    /// <item>Reinstating cancels a waiting suspension: the listing is back as the publisher left it.</item>
    /// </list>
    /// </summary>
    public static OwnerNoticeKind? Merge(OwnerNoticeKind? waiting, OwnerNoticeKind decision) => (waiting, decision) switch
    {
        (OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingKeptSuspended) => OwnerNoticeKind.ListingSuspended,
        (OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingReinstated) => null,
        _ => decision,
    };

    /// <summary>Whether the listing is still in the state the notice describes.</summary>
    public static bool StillApplies(OwnerNoticeKind kind, ListingStatus status) => kind switch
    {
        OwnerNoticeKind.ListingSuspended or OwnerNoticeKind.ListingKeptSuspended => status == ListingStatus.Suspended,
        OwnerNoticeKind.ListingReinstated => status == ListingStatus.Published,
        _ => false,
    };
}

/// <summary>Notices for publishers, recorded with the decision and sent later by a worker (ADR-0094).</summary>
public interface IOwnerNoticeOutbox
{
    /// <summary>
    /// Records a decision for the listing's publisher, merged with the notice already waiting for that
    /// listing (<see cref="OwnerNoticeRules.Merge"/>). Callers run it inside the decision's transaction.
    /// </summary>
    public Task RecordAsync(Guid listingId, OwnerNoticeKind decision, DateTimeOffset recordedAt, CancellationToken cancellationToken = default);

    /// <summary>Marks every notice recorded before <paramref name="recordedBefore"/> as expired; returns how many.</summary>
    public Task<int> ExpireAsync(DateTimeOffset recordedBefore, DateTimeOffset processedAt, CancellationToken cancellationToken = default);

    /// <summary>Waiting notices, oldest first.</summary>
    public Task<IReadOnlyList<OwnerNotice>> ListWaitingAsync(int take, CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks a waiting notice as handled. Returns <c>false</c> if it was handled already, or a newer
    /// decision changed or removed it since it was read.
    /// </summary>
    public Task<bool> TryCompleteAsync(OwnerNotice notice, OwnerNoticeOutcome outcome, DateTimeOffset processedAt, CancellationToken cancellationToken = default);

    /// <summary>Corrects the outcome of a notice already completed as sent.</summary>
    public Task SetOutcomeAsync(Guid noticeId, OwnerNoticeOutcome outcome, CancellationToken cancellationToken = default);
}

/// <summary>Delivers one notice to a publisher; implemented by the host (SMS, or a log in development).</summary>
public interface IOwnerNoticeNotifier
{
    /// <returns><c>false</c> when the publisher cannot be reached (no verified phone).</returns>
    public Task<bool> NotifyAsync(Guid publisherUserId, Guid listingId, OwnerNoticeKind kind, CancellationToken cancellationToken = default);
}

public sealed record OwnerNoticeRun(int Sent, int Unreachable, int Outdated, int Expired);

/// <summary>Sends waiting notices, oldest first, skipping those that expired or no longer apply.</summary>
public sealed class SendOwnerNoticesUseCase(
    IOwnerNoticeOutbox outbox,
    IMarketListingRepository listings,
    IOwnerNoticeNotifier notifier,
    TimeProvider timeProvider)
{
    public async Task<OwnerNoticeRun> ExecuteAsync(
        int maximumNotices,
        TimeSpan maximumAge,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumNotices);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(maximumAge, TimeSpan.Zero);

        DateTimeOffset now = timeProvider.GetUtcNow();
        int expired = await outbox.ExpireAsync(now - maximumAge, now, cancellationToken);
        int sent = 0, unreachable = 0, outdated = 0;

        foreach (OwnerNotice notice in await outbox.ListWaitingAsync(maximumNotices, cancellationToken))
        {
            MarketListing? listing = await listings.FindByIdAsync(notice.ListingId, cancellationToken);
            if (listing is null || !OwnerNoticeRules.StillApplies(notice.Kind, listing.Status))
            {
                if (await outbox.TryCompleteAsync(notice, OwnerNoticeOutcome.Outdated, now, cancellationToken))
                    outdated++;

                continue;
            }

            // Mark first: a crash after sending must not lead to a second message.
            if (!await outbox.TryCompleteAsync(notice, OwnerNoticeOutcome.Sent, now, cancellationToken))
                continue;

            if (await notifier.NotifyAsync(listing.PublisherUserId, listing.Id, notice.Kind, cancellationToken))
            {
                sent++;
            }
            else
            {
                await outbox.SetOutcomeAsync(notice.Id, OwnerNoticeOutcome.Unreachable, cancellationToken);
                unreachable++;
            }
        }

        return new OwnerNoticeRun(sent, unreachable, outdated, expired);
    }
}
