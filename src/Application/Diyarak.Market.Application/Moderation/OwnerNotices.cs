using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application.Moderation;

/// <summary>
/// What a notice tells an owner about a moderator's decision: on their listing (ADR-0094), or on
/// their agency's verification or packages (ADR-0096), or on their payment (ADR-0115); or asking them to confirm their listing is
/// still available, and telling them it was paused when nobody did (ADR-0110). The kind also says what the notice's subject is
/// (<see cref="OwnerNoticeRules.SubjectOf"/>).
/// </summary>
public enum OwnerNoticeKind
{
    ListingSuspended = 1,
    ListingKeptSuspended = 2,
    ListingReinstated = 3,
    AgencyVerified = 4,
    AgencyRejected = 5,
    AgencyPackageAssigned = 6,
    AgencyPackageRevoked = 7,

    /// <summary>The listing the owner sent for review before publication is now public (ADR-0108).</summary>
    ListingApproved = 8,

    /// <summary>The listing the owner sent for review is back in Draft with a note (ADR-0108).</summary>
    ListingRejected = 9,

    /// <summary>The listing was paused because nobody confirmed it was still available (ADR-0110).</summary>
    ListingExpired = 10,

    /// <summary>The owner is asked to confirm the listing is still available before it is paused (ADR-0110).</summary>
    ListingConfirmationRequested = 11,

    /// <summary>The payment for a featured period was confirmed and the period started (ADR-0115).</summary>
    PaymentConfirmed = 12,

    /// <summary>The payment for a featured period was rejected with a note (ADR-0115).</summary>
    PaymentRejected = 13,

    /// <summary>The agency's package ends soon, and no other package continues after it (ADR-0163).</summary>
    AgencyPackageEnding = 14,

    /// <summary>Moderators took the agency's off-plan project down (ADR-0192).</summary>
    ProjectSuspended = 15,

    /// <summary>Moderators looked at the project again and keep it down (ADR-0192).</summary>
    ProjectKeptSuspended = 16,

    /// <summary>Moderators published the project again (ADR-0192).</summary>
    ProjectReinstated = 17,

    /// <summary>The project the agency sent for review is now public (ADR-0193).</summary>
    ProjectApproved = 18,

    /// <summary>The project the agency sent for review is a draft again, with a reason (ADR-0193).</summary>
    ProjectRejected = 19,

    /// <summary>Moderators took the owner's contractor profile down (ADR-0194).</summary>
    ContractorSuspended = 20,

    /// <summary>Moderators looked at the profile again and keep it down (ADR-0194).</summary>
    ContractorKeptSuspended = 21,

    /// <summary>Moderators published the profile again (ADR-0194).</summary>
    ContractorReinstated = 22,

    /// <summary>Moderators took the owner's agency down (ADR-0196).</summary>
    AgencySuspended = 23,

    /// <summary>Moderators looked at the agency again and keep it down (ADR-0196).</summary>
    AgencyKeptSuspended = 24,

    /// <summary>Moderators show the agency again (ADR-0196).</summary>
    AgencyReinstated = 25,

    /// <summary>The contractor profile its owner sent for review is now public (ADR-0202).</summary>
    ContractorApproved = 26,

    /// <summary>The contractor profile its owner sent for review is a draft again, with a reason (ADR-0202).</summary>
    ContractorRejected = 27,

    /// <summary>Visitors see the agency under its new name (ADR-0203).</summary>
    AgencyApproved = 28,

    /// <summary>The account may publish nothing, and what it had published is down (ADR-0310).</summary>
    PublishingStopped = 29,

    /// <summary>The account may publish again (ADR-0310).</summary>
    PublishingAllowed = 30,

    /// <summary>Somebody reviewed the agency (ADR-0325).</summary>
    AgencyReviewed = 31,

    /// <summary>Somebody reviewed the contractor (ADR-0325).</summary>
    ContractorReviewed = 32,
}

/// <summary>What a notice is about; its subject id is the id of that listing, agency, package, payment order, project or contractor.</summary>
public enum OwnerNoticeSubject
{
    Listing = 1,
    Agency = 2,
    AgencyPackage = 3,
    PaymentOrder = 4,
    Project = 5,
    Contractor = 6,

    /// <summary>The owner's account; the subject id is their user id (ADR-0310).</summary>
    Account = 7,

    /// <summary>A review of the owner's agency or contractor profile (ADR-0325).</summary>
    Review = 8,
}

/// <summary>How a notice was handled.</summary>
public enum OwnerNoticeOutcome
{
    /// <summary>Handed to the notifier; marked before sending, so a crash never sends it twice.</summary>
    Sent = 1,

    /// <summary>The owner has no verified email.</summary>
    Unreachable = 2,

    /// <summary>The subject changed since the decision, so the message would be wrong.</summary>
    Outdated = 3,

    /// <summary>Waited longer than the maximum age, e.g. while notices were turned off.</summary>
    Expired = 4,
}

/// <summary>A notice waiting to be sent, about the listing, agency, package, payment order, project or contractor <see cref="SubjectId"/>.</summary>
public sealed record OwnerNotice(Guid Id, Guid SubjectId, OwnerNoticeKind Kind, DateTimeOffset RecordedAt);

public static class OwnerNoticeRules
{
    public static OwnerNoticeSubject SubjectOf(OwnerNoticeKind kind) => kind switch
    {
        OwnerNoticeKind.ListingSuspended or OwnerNoticeKind.ListingKeptSuspended or OwnerNoticeKind.ListingReinstated
            or OwnerNoticeKind.ListingApproved or OwnerNoticeKind.ListingRejected or OwnerNoticeKind.ListingExpired
            or OwnerNoticeKind.ListingConfirmationRequested => OwnerNoticeSubject.Listing,
        OwnerNoticeKind.AgencyVerified or OwnerNoticeKind.AgencyRejected
            or OwnerNoticeKind.AgencySuspended or OwnerNoticeKind.AgencyKeptSuspended
            or OwnerNoticeKind.AgencyReinstated or OwnerNoticeKind.AgencyApproved => OwnerNoticeSubject.Agency,
        OwnerNoticeKind.AgencyPackageAssigned or OwnerNoticeKind.AgencyPackageRevoked
            or OwnerNoticeKind.AgencyPackageEnding => OwnerNoticeSubject.AgencyPackage,
        OwnerNoticeKind.PaymentConfirmed or OwnerNoticeKind.PaymentRejected => OwnerNoticeSubject.PaymentOrder,
        OwnerNoticeKind.ProjectSuspended or OwnerNoticeKind.ProjectKeptSuspended
            or OwnerNoticeKind.ProjectReinstated or OwnerNoticeKind.ProjectApproved or OwnerNoticeKind.ProjectRejected => OwnerNoticeSubject.Project,
        OwnerNoticeKind.ContractorSuspended or OwnerNoticeKind.ContractorKeptSuspended
            or OwnerNoticeKind.ContractorReinstated or OwnerNoticeKind.ContractorApproved or OwnerNoticeKind.ContractorRejected => OwnerNoticeSubject.Contractor,
        OwnerNoticeKind.PublishingStopped or OwnerNoticeKind.PublishingAllowed => OwnerNoticeSubject.Account,
        OwnerNoticeKind.AgencyReviewed or OwnerNoticeKind.ContractorReviewed => OwnerNoticeSubject.Review,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>
    /// Whether several of these for one owner become one message with their number: an agency's
    /// listings come due together, and nobody wants an email for each (ADR-0163). So do reviews that came close together (ADR-0325).
    /// </summary>
    public static bool SharesMessage(OwnerNoticeKind kind) =>
        kind is OwnerNoticeKind.ListingConfirmationRequested or OwnerNoticeKind.ListingExpired
            or OwnerNoticeKind.AgencyReviewed or OwnerNoticeKind.ContractorReviewed;

    /// <summary>Whether the decision came with a reason that its owner has to read (ADR-0292).</summary>
    public static bool HasReason(OwnerNoticeKind kind) => kind is
        OwnerNoticeKind.ListingSuspended or OwnerNoticeKind.ListingKeptSuspended or OwnerNoticeKind.ListingRejected or
        OwnerNoticeKind.ProjectSuspended or OwnerNoticeKind.ProjectKeptSuspended or OwnerNoticeKind.ProjectRejected or
        OwnerNoticeKind.ContractorSuspended or OwnerNoticeKind.ContractorKeptSuspended or OwnerNoticeKind.ContractorRejected or
        OwnerNoticeKind.AgencySuspended or OwnerNoticeKind.AgencyKeptSuspended or OwnerNoticeKind.AgencyRejected or
        OwnerNoticeKind.PaymentRejected or OwnerNoticeKind.PublishingStopped;

    /// <summary>
    /// The notice to keep waiting for a subject after a new decision, given the notice already waiting
    /// (if any); <c>null</c> means nothing is left to tell. The latest decision wins, except:
    /// <list type="bullet">
    /// <item>A waiting suspension absorbs keeping the listing, project, profile or agency suspended: the owner has not heard
    /// of the suspension yet, and their page shows the latest note.</item>
    /// <item>Reinstating cancels a waiting suspension: the listing is back as the publisher left it.</item>
    /// <item>Revoking a package cancels its waiting assignment: the owner never had it (ADR-0096).</item>
    /// </list>
    /// </summary>
    public static OwnerNoticeKind? Merge(OwnerNoticeKind? waiting, OwnerNoticeKind decision)
    {
        if (waiting is { } kind && SubjectOf(kind) != SubjectOf(decision))
            throw new ArgumentException("A decision merges only with a notice about the same kind of subject.", nameof(decision));

        return (waiting, decision) switch
        {
            (OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingKeptSuspended) => OwnerNoticeKind.ListingSuspended,
            (OwnerNoticeKind.ListingSuspended, OwnerNoticeKind.ListingReinstated) => null,
            (OwnerNoticeKind.ProjectSuspended, OwnerNoticeKind.ProjectKeptSuspended) => OwnerNoticeKind.ProjectSuspended,
            (OwnerNoticeKind.ProjectSuspended, OwnerNoticeKind.ProjectReinstated) => null,
            (OwnerNoticeKind.ContractorSuspended, OwnerNoticeKind.ContractorKeptSuspended) => OwnerNoticeKind.ContractorSuspended,
            (OwnerNoticeKind.ContractorSuspended, OwnerNoticeKind.ContractorReinstated) => null,
            (OwnerNoticeKind.AgencySuspended, OwnerNoticeKind.AgencyKeptSuspended) => OwnerNoticeKind.AgencySuspended,
            (OwnerNoticeKind.AgencySuspended, OwnerNoticeKind.AgencyReinstated) => null,
            (OwnerNoticeKind.AgencyPackageAssigned, OwnerNoticeKind.AgencyPackageRevoked) => null,
            (OwnerNoticeKind.PublishingStopped, OwnerNoticeKind.PublishingAllowed) => null,
            _ => decision,
        };
    }

    /// <summary>
    /// Whether the listing is still in the state the notice describes. A rejection applies only while
    /// the draft still carries the moderator's note: a draft sent again and then withdrawn from review
    /// (ADR-0109) no longer does. An expiry applies only while the listing stays paused by it
    /// (ADR-0110), not once the publisher resumed it, even if they paused it again since. A request to
    /// confirm applies only until the publisher confirms the listing.
    /// </summary>
    public static bool StillApplies(OwnerNoticeKind kind, MarketListing listing)
    {
        ArgumentNullException.ThrowIfNull(listing);

        return kind switch
        {
            OwnerNoticeKind.ListingSuspended or OwnerNoticeKind.ListingKeptSuspended => listing.Status == ListingStatus.Suspended,
            OwnerNoticeKind.ListingReinstated or OwnerNoticeKind.ListingApproved => listing.Status == ListingStatus.Published,
            OwnerNoticeKind.ListingRejected => listing.Status == ListingStatus.Draft && listing.ModerationNote is not null,
            OwnerNoticeKind.ListingExpired => listing.Status == ListingStatus.Paused && listing.ExpiredAt is not null,
            OwnerNoticeKind.ListingConfirmationRequested =>
                listing.Status == ListingStatus.Published && listing.ConfirmationRequestedAt is not null,
            _ => false,
        };
    }

    /// <summary>
    /// Whether the agency is still in the state the notice describes: an agency renamed after being
    /// verified, or one that asked again after a rejection, no longer is.
    /// </summary>
    public static bool StillApplies(OwnerNoticeKind kind, AgencyVerificationStatus status) => kind switch
    {
        OwnerNoticeKind.AgencyVerified => status == AgencyVerificationStatus.Verified,
        OwnerNoticeKind.AgencyRejected => status == AgencyVerificationStatus.Rejected,
        _ => false,
    };

    /// <summary>The same for an agency that moderators took down or show again (ADR-0196).</summary>
    public static bool StillApplies(OwnerNoticeKind kind, Agency agency)
    {
        ArgumentNullException.ThrowIfNull(agency);
        return kind switch
        {
            OwnerNoticeKind.AgencySuspended or OwnerNoticeKind.AgencyKeptSuspended => agency.IsSuspended,
            OwnerNoticeKind.AgencyReinstated or OwnerNoticeKind.AgencyApproved => agency.IsPublic,
            _ => StillApplies(kind, agency.VerificationStatus),
        };
    }

    /// <summary>Whether the package is still in the state the notice describes.</summary>
    public static bool StillApplies(OwnerNoticeKind kind, AgencyPackage package, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(package);
        return kind switch
        {
            OwnerNoticeKind.AgencyPackageAssigned or OwnerNoticeKind.AgencyPackageEnding => package.IsActive(now),
            OwnerNoticeKind.AgencyPackageRevoked => package.IsRevoked,
            _ => false,
        };
    }

    /// <summary>Whether the project is still in the state the notice describes.</summary>
    public static bool StillApplies(OwnerNoticeKind kind, OffPlanProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        return kind switch
        {
            OwnerNoticeKind.ProjectSuspended or OwnerNoticeKind.ProjectKeptSuspended => project.SuspensionReason is not null,
            OwnerNoticeKind.ProjectReinstated or OwnerNoticeKind.ProjectApproved => project.IsPublished,
            OwnerNoticeKind.ProjectRejected => project.RejectionReason is not null,
            _ => false,
        };
    }

    /// <summary>Whether the contractor profile is still in the state the notice describes.</summary>
    public static bool StillApplies(OwnerNoticeKind kind, Contractor contractor)
    {
        ArgumentNullException.ThrowIfNull(contractor);
        return kind switch
        {
            OwnerNoticeKind.ContractorSuspended or OwnerNoticeKind.ContractorKeptSuspended => contractor.SuspensionReason is not null,
            OwnerNoticeKind.ContractorReinstated or OwnerNoticeKind.ContractorApproved => contractor.IsPublished,
            OwnerNoticeKind.ContractorRejected => contractor.RejectionReason is not null,
            _ => false,
        };
    }

    /// <summary>Whether the notice says how the payment order was decided.</summary>
    public static bool StillApplies(OwnerNoticeKind kind, PaymentOrderStatus status) => kind switch
    {
        OwnerNoticeKind.PaymentConfirmed => status == PaymentOrderStatus.Paid,
        OwnerNoticeKind.PaymentRejected => status == PaymentOrderStatus.Rejected,
        _ => false,
    };
}

/// <summary>Notices for owners, recorded with the decision and sent later by a worker (ADR-0094).</summary>
public interface IOwnerNoticeOutbox
{
    /// <summary>
    /// Records a decision on a listing, agency, package, payment order, project or contractor for its owner, merged with the notice already
    /// waiting for that subject (<see cref="OwnerNoticeRules.Merge"/>). Callers run it inside the
    /// decision's transaction.
    /// </summary>
    public Task RecordAsync(Guid subjectId, OwnerNoticeKind decision, DateTimeOffset recordedAt, CancellationToken cancellationToken = default);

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

    /// <summary>
    /// Lets a notice completed as sent wait again, as old as it was. When a newer decision waits for the same subject already, that one is
    /// told, and this notice is outdated.
    /// </summary>
    public Task ReturnAsync(Guid noticeId, CancellationToken cancellationToken = default);
}

/// <summary>What a message tells about one listing, agency, package, project or contractor.</summary>
/// <param name="PageId">What the page is about that shows it: the notice's subject, or the listing a payment was for.</param>
/// <param name="Name">What its owner calls it: a listing's headline, or the name of the agency, project or contractor.</param>
/// <param name="Reason">What the moderator wrote, when the decision needs one (<see cref="OwnerNoticeRules.HasReason"/>).</param>
/// <param name="Until">When a package ends.</param>
/// <param name="Rating">The stars of a review. What its author wrote stays on the page, where it can be reported.</param>
public sealed record OwnerNoticeItem(Guid PageId, string? Name = null, string? Reason = null, DateTimeOffset? Until = null, int? Rating = null);

/// <summary>
/// Delivers one message to an owner; implemented by the host (email, or a log in development). Only kinds that share a
/// message (<see cref="OwnerNoticeRules.SharesMessage"/>) come with more than one item.
/// </summary>
public interface IOwnerNoticeNotifier
{
    public Task<MessageDelivery> NotifyAsync(Guid ownerUserId, OwnerNoticeKind kind, IReadOnlyList<OwnerNoticeItem> items, CancellationToken cancellationToken = default);
}

/// <summary>How many messages were sent, and how many notices had nobody to tell, no longer applied, waited too long or wait again.</summary>
public sealed record OwnerNoticeRun(int Sent, int Unreachable, int Outdated, int Expired, int Deferred = 0);

/// <summary>Sends waiting notices, oldest first, skipping those that expired or no longer apply.</summary>
public sealed class SendOwnerNoticesUseCase(
    IOwnerNoticeOutbox outbox,
    IMarketListingRepository listings,
    IAgencyRepository agencies,
    IAgencyPackageRepository packages,
    IPaymentOrderStore orders,
    IOffPlanProjectRepository projects,
    IContractorRepository contractors,
    IPublishingStopStore stops,
    IReviewRepository reviews,
    IReviewEmailStore reviewEmails,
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
        int sent = 0, unreachable = 0, outdated = 0, deferred = 0, deferredMessages = 0;
        var shared = new Dictionary<(Guid OwnerUserId, OwnerNoticeKind Kind), List<(OwnerNotice Notice, OwnerNoticeItem Item)>>();

        foreach (OwnerNotice notice in await outbox.ListWaitingAsync(maximumNotices, cancellationToken))
        {
            if (deferredMessages == MessageRuns.MaximumDeferred)
                break;

            if (await FindRecipientIfStillAppliesAsync(notice, now, cancellationToken) is not { } recipient)
            {
                if (await outbox.TryCompleteAsync(notice, OwnerNoticeOutcome.Outdated, now, cancellationToken))
                    outdated++;

                continue;
            }

            if (OwnerNoticeRules.SharesMessage(notice.Kind))
            {
                if (!shared.TryGetValue((recipient.OwnerUserId, notice.Kind), out List<(OwnerNotice, OwnerNoticeItem)>? group))
                    shared[(recipient.OwnerUserId, notice.Kind)] = group = [];

                group.Add((notice, recipient.Item));
                continue;
            }

            await SendAsync(recipient.OwnerUserId, [(notice, recipient.Item)]);
        }

        foreach (((Guid ownerUserId, _), List<(OwnerNotice Notice, OwnerNoticeItem Item)> group) in shared)
        {
            if (deferredMessages < MessageRuns.MaximumDeferred)
                await SendAsync(ownerUserId, group);
        }

        return new OwnerNoticeRun(sent, unreachable, outdated, expired, deferred);

        async Task SendAsync(Guid ownerUserId, List<(OwnerNotice Notice, OwnerNoticeItem Item)> group)
        {
            // Mark first: a crash after sending must not lead to a second message.
            var marked = new List<(OwnerNotice Notice, OwnerNoticeItem Item)>();
            foreach ((OwnerNotice Notice, OwnerNoticeItem Item) entry in group)
            {
                if (await outbox.TryCompleteAsync(entry.Notice, OwnerNoticeOutcome.Sent, now, cancellationToken))
                    marked.Add(entry);
            }

            if (marked.Count == 0)
                return;

            switch (await notifier.NotifyAsync(ownerUserId, marked[0].Notice.Kind, [.. marked.Select(entry => entry.Item)], cancellationToken))
            {
                case MessageDelivery.Unreachable:
                    foreach ((OwnerNotice notice, _) in marked)
                        await outbox.SetOutcomeAsync(notice.Id, OwnerNoticeOutcome.Unreachable, cancellationToken);

                    unreachable += marked.Count;
                    break;

                case MessageDelivery.Deferred:
                    foreach ((OwnerNotice notice, _) in marked)
                        await outbox.ReturnAsync(notice.Id, cancellationToken);

                    deferred += marked.Count;
                    deferredMessages++;
                    break;

                default:
                    sent++;
                    break;
            }
        }
    }

    /// <summary>
    /// The user to tell: the listing's publisher, the owner of the agency or the payer; and what
    /// the message says about it. <c>null</c> when the subject is gone or no longer in the state the notice
    /// describes.
    /// </summary>
    private async Task<(Guid OwnerUserId, OwnerNoticeItem Item)?> FindRecipientIfStillAppliesAsync(OwnerNotice notice, DateTimeOffset now, CancellationToken cancellationToken)
    {
        bool hasReason = OwnerNoticeRules.HasReason(notice.Kind);
        switch (OwnerNoticeRules.SubjectOf(notice.Kind))
        {
            case OwnerNoticeSubject.Listing:
                MarketListing? listing = await listings.FindByIdAsync(notice.SubjectId, cancellationToken);
                return listing is not null && OwnerNoticeRules.StillApplies(notice.Kind, listing) ? (listing.PublisherUserId, new OwnerNoticeItem(listing.Id, listing.Headline?.Value, hasReason ? listing.ModerationNote : null)) : null;

            case OwnerNoticeSubject.Agency:
                Agency? agency = await agencies.FindByIdAsync(notice.SubjectId, cancellationToken);
                if (agency is null || !OwnerNoticeRules.StillApplies(notice.Kind, agency))
                    return null;

                string? reason = !hasReason ? null : notice.Kind == OwnerNoticeKind.AgencyRejected ? agency.VerificationNote : agency.SuspensionReason;
                return (agency.OwnerUserId, new OwnerNoticeItem(agency.Id, agency.Name, reason));

            case OwnerNoticeSubject.PaymentOrder:
                // An order kept for the accounts after its payer's account was deleted has nobody to tell.
                PaymentOrder? order = await orders.FindAsync(notice.SubjectId, cancellationToken);
                if (order is null || order.UserId == Guid.Empty || !OwnerNoticeRules.StillApplies(notice.Kind, order.Status))
                    return null;

                MarketListing? paidFor = await listings.FindByIdAsync(order.ListingId, cancellationToken);
                return (order.UserId, new OwnerNoticeItem(order.ListingId, paidFor?.Headline?.Value, hasReason ? order.DecisionNote : null));

            case OwnerNoticeSubject.Project:
                OffPlanProject? project = await projects.FindByIdAsync(notice.SubjectId, cancellationToken);
                return project is not null && OwnerNoticeRules.StillApplies(notice.Kind, project) &&
                    await agencies.FindByIdAsync(project.AgencyId, cancellationToken) is { } developer
                        ? (developer.OwnerUserId, new OwnerNoticeItem(project.Id, project.Name, hasReason ? project.SuspensionReason ?? project.RejectionReason : null))
                        : null;

            case OwnerNoticeSubject.Contractor:
                Contractor? contractor = await contractors.FindByIdAsync(notice.SubjectId, cancellationToken);
                return contractor is not null && OwnerNoticeRules.StillApplies(notice.Kind, contractor)
                    ? (contractor.OwnerUserId, new OwnerNoticeItem(contractor.Id, contractor.Name, hasReason ? contractor.SuspensionReason ?? contractor.RejectionReason : null))
                    : null;

            case OwnerNoticeSubject.Account:
                PublishingStop? stop = await stops.FindAsync(notice.SubjectId, cancellationToken);
                return stop is not null == (notice.Kind == OwnerNoticeKind.PublishingStopped)
                    ? (notice.SubjectId, new OwnerNoticeItem(notice.SubjectId, Reason: stop?.Reason))
                    : null;

            case OwnerNoticeSubject.Review:
                // Whoever turned these emails off still sees the review on the site (ADR-0326).
                return await FindReviewedAsync(notice.SubjectId, cancellationToken) is { } reviewed &&
                    !await reviewEmails.AreStoppedAsync(reviewed.OwnerUserId, cancellationToken)
                    ? reviewed
                    : null;

            default:
                AgencyPackage? package = await packages.FindByIdAsync(notice.SubjectId, cancellationToken);
                if (package is null || !OwnerNoticeRules.StillApplies(notice.Kind, package, now))
                    return null;

                // Another package that lasts longer came while the notice waited.
                if (notice.Kind == OwnerNoticeKind.AgencyPackageEnding &&
                    (await packages.FindActiveByAgencyAsync(package.AgencyId, now, cancellationToken))?.Id != package.Id)
                {
                    return null;
                }

                Agency? owner = await agencies.FindByIdAsync(package.AgencyId, cancellationToken);
                return owner is null ? null : (owner.OwnerUserId, new OwnerNoticeItem(package.Id, owner.Name, Until: package.IsRevoked ? null : package.ExpiresAt));
        }
    }
    /// <summary>Nobody is told of a review that they answered already, that visitors do not see, or on a page that is down (ADR-0325).</summary>
    private async Task<(Guid OwnerUserId, OwnerNoticeItem Item)?> FindReviewedAsync(Guid reviewId, CancellationToken cancellationToken)
    {
        Review? review = await reviews.FindByIdAsync(reviewId, cancellationToken);
        if (review is null || review.Reply is not null || await stops.FindAsync(review.AuthorUserId, cancellationToken) is not null)
            return null;

        if (review.SubjectType == ReviewSubjectType.Agency)
        {
            return await agencies.FindByIdAsync(review.SubjectId, cancellationToken) is { IsPublic: true } agency
                ? (agency.OwnerUserId, new OwnerNoticeItem(agency.Id, agency.Name, Rating: review.Rating))
                : null;
        }

        return await contractors.FindByIdAsync(review.SubjectId, cancellationToken) is { IsPublished: true } contractor
            ? (contractor.OwnerUserId, new OwnerNoticeItem(contractor.Id, contractor.Name, Rating: review.Rating))
            : null;
    }
}
