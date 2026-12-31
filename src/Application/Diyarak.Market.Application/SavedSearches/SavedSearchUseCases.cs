using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.SavedSearches;

public sealed record SavedSearch(
    Guid Id,
    Guid UserId,
    string Name,
    string Query,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastSeenAt,
    bool AlertsEnabled = false,
    DateTimeOffset? LastAlertedAt = null)
{
    /// <summary>Listings published after this instant are "new" for alerts.</summary>
    public DateTimeOffset AlertSince => LastAlertedAt is { } alerted && alerted > LastSeenAt ? alerted : LastSeenAt;
}

/// <summary>A saved search with the number of Listings published since the user last opened it.</summary>
public sealed record SavedSearchSummary(
    SavedSearch Search,
    int NewListingCount,
    bool NewListingCountCapped);

public interface ISavedSearchStore
{
    /// <summary>
    /// Returns <see langword="false"/>, and keeps nothing, when the user already saved this search. The caller has looked before, but
    /// two requests at the same moment both find nothing (ADR-0160).
    /// </summary>
    public Task<bool> TryAddAsync(SavedSearch search, CancellationToken cancellationToken = default);

    /// <summary>The user's saved searches, newest first.</summary>
    public Task<IReadOnlyList<SavedSearch>> ListAsync(Guid userId, CancellationToken cancellationToken = default);

    public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default);

    public Task<bool> ExistsWithQueryAsync(Guid userId, string query, CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when the search does not exist or belongs to someone else.</returns>
    public Task<bool> MarkSeenAsync(Guid userId, Guid searchId, DateTimeOffset seenAt, CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when the search does not exist or belongs to someone else.</returns>
    public Task<bool> DeleteAsync(Guid userId, Guid searchId, CancellationToken cancellationToken = default);

    /// <returns><c>false</c> when the search does not exist or belongs to someone else.</returns>
    public Task<bool> SetAlertsAsync(Guid userId, Guid searchId, bool enabled, CancellationToken cancellationToken = default);

    /// <summary>Turns off the alerts of all the user's searches; also succeeds when none was on.</summary>
    public Task StopAlertsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Users with at least one alerting search who were not alerted after <paramref name="alertedBefore"/>,
    /// least recently checked first, so a capped run reaches every user in turn (ADR-0092).
    /// </summary>
    public Task<IReadOnlyList<Guid>> ListUsersDueForAlertsAsync(DateTimeOffset alertedBefore, int take, CancellationToken cancellationToken = default);

    /// <summary>Stamps every alerting search of the user, so the next alert counts from now; also counts as a check.</summary>
    public Task MarkAlertedAsync(Guid userId, DateTimeOffset alertedAt, CancellationToken cancellationToken = default);

    /// <summary>Records that a run checked the user and found nothing to send, which moves them to the back of the queue.</summary>
    public Task MarkAlertCheckedAsync(Guid userId, DateTimeOffset checkedAt, CancellationToken cancellationToken = default);

    /// <summary>
    /// Takes back an alert that did not go out: searches still marked with <paramref name="alertedAt"/> get the time they had when they were
    /// read, <paramref name="before"/>. When the user was last checked stays, so others come first.
    /// </summary>
    public Task ReturnAlertAsync(IReadOnlyList<SavedSearch> before, DateTimeOffset alertedAt, CancellationToken cancellationToken = default);
}

/// <summary>Turns a stored query into search criteria; owned by the API, which defines the query format.</summary>
public delegate PublishedListingSearchCriteria? SavedSearchCriteriaParser(string query);

public static class SavedSearchErrors
{
    public const int MaximumSearches = 20;

    public const int MaximumNameLength = 80;

    public const int MaximumQueryLength = 1000;

    /// <summary>"New" counts stop here; the portal shows "99+".</summary>
    public const int NewListingCountCap = 99;

    public static Error InvalidRequest { get; } =
        Error.Validation(
            "market.saved_search.invalid_request",
            "The name, search query and actor must be valid.");

    public static Error NotFound { get; } =
        Error.NotFound(
            "market.saved_search.not_found",
            "The saved search does not exist.");

    public static Error LimitReached { get; } =
        Error.Conflict(
            "market.saved_search.limit_reached",
            $"A user can keep at most {MaximumSearches} saved searches.");

    public static Error Duplicate { get; } =
        Error.Conflict(
            "market.saved_search.duplicate",
            "This search is already saved.");

    public static Error InvalidStopLink { get; } =
        Error.Validation(
            "market.saved_search.invalid_stop_link",
            "The link to stop alerts is incomplete or no longer valid.");

    public static Error AlertsUnavailable { get; } =
        Error.Conflict(
            "market.saved_search.alerts_unavailable",
            "This server does not send alerts for saved searches.");
}

public sealed class CreateSavedSearchUseCase(
    ISavedSearchStore store,
    IMarketTransactionRunner transactionRunner,
    TimeProvider timeProvider)
{
    /// <summary>Saves a search. The caller has already validated and canonicalised the query.</summary>
    public async Task<Result<SavedSearch>> ExecuteAsync(
        Guid actorUserId,
        string name,
        string query,
        CancellationToken cancellationToken = default)
    {
        string trimmedName = (name ?? string.Empty).Trim();

        if (actorUserId == Guid.Empty ||
            trimmedName.Length is 0 or > SavedSearchErrors.MaximumNameLength ||
            trimmedName.Any(char.IsControl) ||
            query is null ||
            query.Length > SavedSearchErrors.MaximumQueryLength)
        {
            return Result.Failure<SavedSearch>(SavedSearchErrors.InvalidRequest);
        }

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                if (await store.ExistsWithQueryAsync(actorUserId, query, token))
                    return Result.Failure<SavedSearch>(SavedSearchErrors.Duplicate);

                if (await store.CountAsync(actorUserId, token) >= SavedSearchErrors.MaximumSearches)
                    return Result.Failure<SavedSearch>(SavedSearchErrors.LimitReached);

                DateTimeOffset now = timeProvider.GetUtcNow();
                var search = new SavedSearch(Guid.NewGuid(), actorUserId, trimmedName, query, now, now);
                return await store.TryAddAsync(search, token)
                    ? Result.Success(search)
                    : Result.Failure<SavedSearch>(SavedSearchErrors.Duplicate);
            },
            cancellationToken);
    }
}

public sealed class ListSavedSearchesUseCase(
    ISavedSearchStore store,
    IPublishedListingQuery listings)
{
    public async Task<Result<IReadOnlyList<SavedSearchSummary>>> ExecuteAsync(
        Guid actorUserId,
        SavedSearchCriteriaParser parse,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parse);

        if (actorUserId == Guid.Empty)
            return Result.Failure<IReadOnlyList<SavedSearchSummary>>(SavedSearchErrors.InvalidRequest);

        IReadOnlyList<SavedSearch> searches = await store.ListAsync(actorUserId, cancellationToken);
        var summaries = new List<SavedSearchSummary>(searches.Count);

        foreach (SavedSearch search in searches)
        {
            // A query that no longer parses (e.g. after a format change) still lists, with no count.
            PublishedListingSearchCriteria? criteria = parse(search.Query);
            int count = 0;

            if (criteria is not null)
            {
                count = await listings.CountAsync(
                    criteria with { PublishedAfter = search.LastSeenAt },
                    SavedSearchErrors.NewListingCountCap + 1,
                    cancellationToken);
            }

            summaries.Add(new SavedSearchSummary(
                search,
                Math.Min(count, SavedSearchErrors.NewListingCountCap),
                count > SavedSearchErrors.NewListingCountCap));
        }

        return Result.Success<IReadOnlyList<SavedSearchSummary>>(summaries);
    }
}

/// <summary>Records that the user opened the search, resetting its "new" count.</summary>
public sealed class MarkSavedSearchSeenUseCase(ISavedSearchStore store, TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(Guid actorUserId, Guid searchId, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty || searchId == Guid.Empty)
            return Result.Failure(SavedSearchErrors.InvalidRequest);

        return await store.MarkSeenAsync(actorUserId, searchId, timeProvider.GetUtcNow(), cancellationToken)
            ? Result.Success()
            : Result.Failure(SavedSearchErrors.NotFound);
    }
}

public sealed class DeleteSavedSearchUseCase(ISavedSearchStore store)
{
    public async Task<Result> ExecuteAsync(Guid actorUserId, Guid searchId, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty || searchId == Guid.Empty)
            return Result.Failure(SavedSearchErrors.InvalidRequest);

        return await store.DeleteAsync(actorUserId, searchId, cancellationToken)
            ? Result.Success()
            : Result.Failure(SavedSearchErrors.NotFound);
    }
}

public sealed class SetSavedSearchAlertsUseCase(ISavedSearchStore store)
{
    public async Task<Result> ExecuteAsync(Guid actorUserId, Guid searchId, bool enabled, CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty || searchId == Guid.Empty)
            return Result.Failure(SavedSearchErrors.InvalidRequest);

        return await store.SetAlertsAsync(actorUserId, searchId, enabled, cancellationToken)
            ? Result.Success()
            : Result.Failure(SavedSearchErrors.NotFound);
    }
}

/// <summary>Stops all alerts of whoever has a link from one of them, without signing in (ADR-0291).</summary>
public sealed class StopSavedSearchAlertsUseCase(ISavedSearchStore store)
{
    public async Task<Result> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Result.Failure(SavedSearchErrors.InvalidStopLink);

        await store.StopAlertsAsync(userId, cancellationToken);
        return Result.Success();
    }
}

/// <summary>Delivers one alert to a user; implemented by the host (email, or a log in development).</summary>
public interface ISavedSearchAlertNotifier
{
    public Task<MessageDelivery> NotifyAsync(Guid userId, int newListingCount, CancellationToken cancellationToken = default);
}

public sealed record SavedSearchAlertRun(int UsersChecked, int AlertsSent, int Deferred = 0);

/// <summary>
/// One alert run (ADR-0070): for each due user, count Listings published since each alerting
/// search was last opened or alerted, and send at most one message summarising them.
/// </summary>
public sealed class SendSavedSearchAlertsUseCase(
    ISavedSearchStore store,
    IPublishedListingQuery listings,
    ISavedSearchAlertNotifier notifier,
    TimeProvider timeProvider)
{
    /// <summary>A user gets at most one alert per this interval.</summary>
    public static readonly TimeSpan MinimumInterval = TimeSpan.FromHours(20);

    public async Task<SavedSearchAlertRun> ExecuteAsync(
        SavedSearchCriteriaParser parse,
        int maximumUsers,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(parse);

        DateTimeOffset now = timeProvider.GetUtcNow();
        IReadOnlyList<Guid> users = await store.ListUsersDueForAlertsAsync(now - MinimumInterval, maximumUsers, cancellationToken);
        int sent = 0, deferred = 0, usersChecked = 0;

        foreach (Guid userId in users)
        {
            if (deferred == MessageRuns.MaximumDeferred)
                break;

            usersChecked++;
            int total = 0;
            SavedSearch[] searches = [.. (await store.ListAsync(userId, cancellationToken)).Where(item => item.AlertsEnabled)];

            foreach (SavedSearch search in searches)
            {
                if (parse(search.Query) is not { } criteria)
                    continue;

                total += await listings.CountAsync(
                    criteria with { PublishedAfter = search.AlertSince },
                    SavedSearchErrors.NewListingCountCap + 1,
                    cancellationToken);
            }

            if (total == 0)
            {
                // Without this stamp, users with nothing new would fill every capped run and the
                // users after them would never be checked (ADR-0092).
                await store.MarkAlertCheckedAsync(userId, now, cancellationToken);
                continue;
            }

            // Stamp first: a crash after sending must not lead to a second message.
            await store.MarkAlertedAsync(userId, now, cancellationToken);
            switch (await notifier.NotifyAsync(userId, Math.Min(total, SavedSearchErrors.NewListingCountCap), cancellationToken))
            {
                case MessageDelivery.Sent:
                    sent++;
                    break;

                case MessageDelivery.Deferred:
                    await store.ReturnAlertAsync(searches, now, cancellationToken);
                    deferred++;
                    break;
            }
        }

        return new SavedSearchAlertRun(usersChecked, sent, deferred);
    }
}
