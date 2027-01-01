using System.Globalization;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.Moderation;

/// <summary>Moderators let an account publish nothing (ADR-0310).</summary>
/// <param name="UserId">The account.</param>
/// <param name="StoppedAt">Since when.</param>
/// <param name="Reason">What its owner is told.</param>
public sealed record PublishingStop(Guid UserId, DateTimeOffset StoppedAt, string Reason);

/// <param name="Stop">The stop.</param>
/// <param name="Email">The account's email address.</param>
public sealed record PublishingStopItem(PublishingStop Stop, string? Email);

/// <summary>An account whose number a stopped account had (ADR-0311).</summary>
/// <param name="UserId">The account.</param>
/// <param name="Email">Its email address.</param>
/// <param name="StoppedUserId">The stopped account.</param>
/// <param name="StoppedEmail">The email address of that one.</param>
public sealed record ReusedNumber(Guid UserId, string? Email, Guid StoppedUserId, string? StoppedEmail);

public sealed record PublisherListing(Guid Id, string? Headline, ListingStatus Status);

/// <summary>An agency or a contractor profile of an account.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsVisible">Whether visitors see it.</param>
/// <param name="IsWaiting">Whether it waits for moderators before visitors see it.</param>
/// <param name="IsSuspended">Whether moderators took it down.</param>
public sealed record PublisherPage(Guid Id, string Name, bool IsVisible, bool IsWaiting, bool IsSuspended);

/// <summary>What an account has published, for a moderator who decides about all of it.</summary>
/// <param name="UserId">The account.</param>
/// <param name="Email">Its email address.</param>
/// <param name="CreatedAt">When it was opened.</param>
/// <param name="ListingCounts">How many listings it has in each status.</param>
/// <param name="Listings">The latest of them.</param>
/// <param name="Agency">Its agency, if it has one.</param>
/// <param name="Contractor">Its contractor profile, if it has one.</param>
/// <param name="Stop">Set while it may publish nothing.</param>
/// <param name="Restorable">How many listings the stop took down and could bring back as they were (ADR-0321).</param>
/// <param name="Reviews">How many reviews it wrote, which nobody sees while it is stopped (ADR-0322).</param>
/// <param name="LatestReviews">The latest of them (ADR-0323).</param>
/// <param name="SameNumber">Stopped accounts that had its number, until moderators say that it is somebody else (ADR-0311).</param>
public sealed record PublisherAccount(
    Guid UserId,
    EmailAddress Email,
    DateTimeOffset CreatedAt,
    IReadOnlyDictionary<ListingStatus, int> ListingCounts,
    IReadOnlyList<PublisherListing> Listings,
    PublisherPage? Agency,
    PublisherPage? Contractor,
    PublishingStop? Stop,
    int Restorable,
    int Reviews,
    IReadOnlyList<ReviewForModeration> LatestReviews,
    IReadOnlyList<PublishingStopItem> SameNumber)
{
    public const int ReviewsShown = 20;
}

/// <summary>A listing that a stop took down, and that is still as it was then (ADR-0321).</summary>
/// <param name="Id">The listing.</param>
/// <param name="WasPaused">Whether its owner had paused it.</param>
public sealed record StoppedListing(Guid Id, bool WasPaused);

public interface IPublishingStopStore
{
    public Task<PublishingStop?> FindAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>The latest first.</summary>
    public Task<IReadOnlyList<PublishingStopItem>> ListAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns <see langword="false"/> when the account is stopped already. Runs inside a transaction, and waits for a listing that the
    /// account is publishing at this moment.
    /// </summary>
    public Task<bool> TryAddAsync(PublishingStop stop, CancellationToken cancellationToken = default);

    public Task<bool> RemoveAsync(Guid userId, CancellationToken cancellationToken = default);

    public Task<PublisherAccount?> FindAccountAsync(Guid userId, int listings, CancellationToken cancellationToken = default);

    /// <summary>Remembers what the stop took down, and how it looked, after it was suspended.</summary>
    public Task RecordStoppedListingsAsync(Guid userId, IReadOnlyCollection<StoppedListing> listings, CancellationToken cancellationToken = default);

    /// <summary>
    /// Those of them that are still suspended, and that neither their owner nor a moderator has changed since. The listing, its property
    /// and its photos count; asking for a review does not.
    /// </summary>
    public Task<IReadOnlyList<StoppedListing>> ListUnchangedAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Listings that visitors see, that are paused, or that wait for moderators.</summary>
    public Task<IReadOnlyList<PublisherListing>> ListOpenListingsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Whether the account has a number that a stopped one had when it was stopped. What it publishes then waits for moderators,
    /// whatever the setting is, until they say that it is somebody else (ADR-0311).
    /// </summary>
    public Task<bool> UsesStoppedNumberAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Accounts like that with something that visitors see, or that waits for moderators.</summary>
    public Task<IReadOnlyList<ReusedNumber>> ListReusedNumbersAsync(CancellationToken cancellationToken = default);

    /// <returns>Whether there was such a number.</returns>
    public Task<bool> ClearNumberAsync(Guid userId, DateTimeOffset at, CancellationToken cancellationToken = default);
}

/// <param name="Account">The account.</param>
/// <param name="IsModerator">Moderators and administrators cannot be stopped.</param>
public sealed record PublisherForModerators(PublisherAccount Account, bool IsModerator);

public sealed class GetPublisherForModeratorsUseCase(IPublishingStopStore stops, IModeratorRepository moderators, IConfiguredModerators configured)
{
    public const int Listings = 50;

    public async Task<Result<PublisherForModerators>> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (await stops.FindAccountAsync(userId, Listings, cancellationToken) is not { } account)
            return Result.Failure<PublisherForModerators>(PublishingStopErrors.AccountNotFound);

        return Result.Success(new PublisherForModerators(
            account,
            configured.Contains(account.Email) || await moderators.IsModeratorAsync(userId, cancellationToken)));
    }
}

/// <summary>
/// Takes down everything that visitors see of an account, and lets it publish nothing until moderators allow it again (ADR-0310).
/// Everything happens, or nothing. The owner gets one message, not one for each listing.
/// </summary>
public sealed class StopPublishingUseCase(
    IPublishingStopStore stops,
    GetPublisherForModeratorsUseCase publishers,
    ModerateListingUseCase moderateListing,
    ModerateAgencyUseCase moderateAgency,
    ModerateContractorUseCase moderateContractor,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    public const int MaximumReasonLength = 500;

    public async Task<Result> ExecuteAsync(Guid userId, Guid moderatorUserId, string? reason, CancellationToken cancellationToken = default)
    {
        if (moderatorUserId == Guid.Empty || reason?.Trim() is not { Length: > 0 and <= MaximumReasonLength } why)
            return Result.Failure(PublishingStopErrors.InvalidRequest);

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Result<PublisherForModerators> found = await publishers.ExecuteAsync(userId, token);
                if (found.IsFailure)
                    return Result.Failure(found.Error);

                if (found.Value.IsModerator)
                    return Result.Failure(PublishingStopErrors.Moderator);

                DateTimeOffset now = timeProvider.GetUtcNow();
                if (!await stops.TryAddAsync(new PublishingStop(userId, now, why), token))
                    return Result.Failure(PublishingStopErrors.AlreadyStopped);

                // Read after the stop, which waited for a listing that was being published.
                IReadOnlyList<PublisherListing> open = await stops.ListOpenListingsAsync(userId, token);
                foreach (PublisherListing listing in open)
                {
                    Result decided = await moderateListing.ExecuteAsync(
                        listing.Id,
                        moderatorUserId,
                        listing.Status == ListingStatus.PendingReview ? ModerationAction.Reject : ModerationAction.Suspend,
                        why,
                        tellOwner: false,
                        cancellationToken: token);
                    if (decided.IsFailure)
                        return decided;
                }

                await stops.RecordStoppedListingsAsync(
                    userId,
                    [.. open.Where(listing => listing.Status != ListingStatus.PendingReview).Select(listing => new StoppedListing(listing.Id, listing.Status == ListingStatus.Paused))],
                    token);

                if (found.Value.Account.Agency is { IsSuspended: false } agency)
                {
                    Result decided = await moderateAgency.ExecuteAsync(
                        agency.Id, moderatorUserId, AgencyModerationAction.Suspend, why, tellOwner: false, cancellationToken: token);
                    if (decided.IsFailure)
                        return decided;
                }

                if (found.Value.Account.Contractor is { } contractor && (contractor.IsVisible || contractor.IsWaiting))
                {
                    Result decided = await moderateContractor.ExecuteAsync(
                        contractor.Id,
                        moderatorUserId,
                        contractor.IsWaiting ? ContractorModerationAction.Reject : ContractorModerationAction.Suspend,
                        why,
                        tellOwner: false,
                        cancellationToken: token);
                    if (decided.IsFailure)
                        return decided;
                }

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        now,
                        moderatorUserId,
                        ModerationLogAction.PublishingStopped,
                        ModerationLogSubject.Account,
                        userId,
                        why,
                        string.Create(CultureInfo.InvariantCulture, $"listings={open.Count}")),
                    token);
                await notices.RecordAsync(userId, OwnerNoticeKind.PublishingStopped, now, token);
                return Result.Success();
            },
            cancellationToken);
    }
}

/// <summary>
/// Lets an account publish again. What was taken down stays down until moderators show it again or its owner publishes it anew:
/// each needs a look of its own. When the stop was a mistake, its listings come back as they were, without those that changed (ADR-0321).
/// </summary>
public sealed class AllowPublishingUseCase(
    IPublishingStopStore stops,
    ModerateListingUseCase moderateListing,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    /// <param name="userId">The account.</param>
    /// <param name="moderatorUserId">Who decides.</param>
    /// <param name="restore">Whether the stop was a mistake, and its listings come back.</param>
    /// <param name="cancellationToken">Cancels the work.</param>
    public Task<Result> ExecuteAsync(Guid userId, Guid moderatorUserId, bool restore = false, CancellationToken cancellationToken = default) =>
        transactionRunner.ExecuteAsync(
            async token =>
            {
                // Read before the stop is removed, which forgets them.
                IReadOnlyList<StoppedListing> unchanged = restore ? await stops.ListUnchangedAsync(userId, token) : [];
                if (!await stops.RemoveAsync(userId, token))
                    return Result.Failure(PublishingStopErrors.NotStopped);

                foreach (StoppedListing stopped in unchanged)
                {
                    Result decided = await moderateListing.ExecuteAsync(
                        stopped.Id, moderatorUserId, ModerationAction.Reinstate, returnFeaturedTime: true, tellOwner: false, asPaused: stopped.WasPaused, cancellationToken: token);
                    if (decided.IsFailure)
                        return decided;
                }

                DateTimeOffset now = timeProvider.GetUtcNow();
                await log.AppendAsync(
                    ModerationLogEntries.Create(now, moderatorUserId, ModerationLogAction.PublishingAllowed, ModerationLogSubject.Account, userId,
                        details: restore ? string.Create(CultureInfo.InvariantCulture, $"restoredListings={unchanged.Count}") : null),
                    token);
                await notices.RecordAsync(userId, OwnerNoticeKind.PublishingAllowed, now, token);
                return Result.Success();
            },
            cancellationToken);
}

/// <summary>
/// A moderator says that an account with the number of a stopped one is somebody else, such as a relative or a later owner of
/// the number (ADR-0311). It then publishes as everybody does.
/// </summary>
public sealed class ClearNumberUseCase(IPublishingStopStore stops, IMarketTransactionRunner transactionRunner, IModerationLog log, TimeProvider timeProvider)
{
    public Task<Result> ExecuteAsync(Guid userId, Guid moderatorUserId, CancellationToken cancellationToken = default) =>
        transactionRunner.ExecuteAsync(
            async token =>
            {
                DateTimeOffset now = timeProvider.GetUtcNow();
                if (!await stops.ClearNumberAsync(userId, now, token))
                    return Result.Failure(PublishingStopErrors.NoStoppedNumber);

                await log.AppendAsync(
                    ModerationLogEntries.Create(now, moderatorUserId, ModerationLogAction.PublishingNumberCleared, ModerationLogSubject.Account, userId),
                    token);
                return Result.Success();
            },
            cancellationToken);
}

public static class PublishingStopErrors
{
    /// <summary>What the owner gets when publishing anything.</summary>
    public static Error Stopped { get; } =
        Error.Conflict("market.publishing_stopped", "Moderators stopped this account from publishing.");

    /// <summary>What moderators get when they show something of a stopped account again.</summary>
    public static Error OwnerStopped { get; } =
        Error.Conflict("moderation.publishing.owner_stopped", "The account is stopped; let it publish first.");

    public static Error InvalidRequest { get; } =
        Error.Validation("moderation.publishing.invalid_request", $"Give a reason of at most {StopPublishingUseCase.MaximumReasonLength} characters.");

    public static Error AccountNotFound { get; } =
        Error.NotFound("moderation.publishing.account_not_found", "This account does not exist.");

    public static Error Moderator { get; } =
        Error.Conflict("moderation.publishing.moderator", "A moderator cannot be stopped; end the role first.");

    public static Error AlreadyStopped { get; } =
        Error.Conflict("moderation.publishing.already_stopped", "This account is stopped already.");

    public static Error NotStopped { get; } =
        Error.NotFound("moderation.publishing.not_stopped", "This account is not stopped.");

    public static Error NoStoppedNumber { get; } =
        Error.NotFound("moderation.publishing.no_stopped_number", "No stopped account has the number of this one.");
}
