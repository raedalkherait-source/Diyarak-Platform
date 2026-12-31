using Diyarak.Market.Application.SavedSearches;
using Diyarak.Platform.BuildingBlocks;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace Diyarak.Market.Application.Tests;

public sealed class SavedSearchUseCaseTests
{
    private static readonly Guid User = Guid.NewGuid();

    [Fact]
    public async Task Creates_a_trimmed_search_and_rejects_duplicates()
    {
        var store = new Store();
        CreateSavedSearchUseCase useCase = new(store, new StubMarketTransactionRunner(), new FakeTimeProvider(Now));

        Result<SavedSearch> created = await useCase.ExecuteAsync(User, "  شقق في المزة ", "governorate=Damascus");
        Result<SavedSearch> again = await useCase.ExecuteAsync(User, "other name", "governorate=Damascus");

        Assert.True(created.IsSuccess);
        Assert.Equal("شقق في المزة", created.Value.Name);
        Assert.Equal(Now, created.Value.LastSeenAt);
        Assert.Equal(SavedSearchErrors.Duplicate, again.Error);
        Assert.Single(store.Items);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bad\nname")]
    public async Task Rejects_invalid_names(string name)
    {
        Result<SavedSearch> result = await new CreateSavedSearchUseCase(new Store(), new StubMarketTransactionRunner(), new FakeTimeProvider(Now))
            .ExecuteAsync(User, name, "governorate=Damascus");

        Assert.Equal(SavedSearchErrors.InvalidRequest, result.Error);
    }

    [Fact]
    public async Task Enforces_the_per_user_limit()
    {
        var store = new Store();
        for (int index = 0; index < SavedSearchErrors.MaximumSearches; index++)
            store.Items.Add(new SavedSearch(Guid.NewGuid(), User, "s", $"q={index}", Now, Now));

        Result<SavedSearch> result = await new CreateSavedSearchUseCase(store, new StubMarketTransactionRunner(), new FakeTimeProvider(Now))
            .ExecuteAsync(User, "one more", "governorate=Aleppo");

        Assert.Equal(SavedSearchErrors.LimitReached, result.Error);
    }

    [Fact]
    public async Task Lists_with_new_counts_since_last_seen_and_caps_them()
    {
        var store = new Store();
        var seen = new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.Zero);
        store.Items.Add(new SavedSearch(Guid.NewGuid(), User, "few", "a", seen, seen));
        store.Items.Add(new SavedSearch(Guid.NewGuid(), User, "many", "b", seen, seen));
        store.Items.Add(new SavedSearch(Guid.NewGuid(), User, "broken", "c", seen, seen));
        var listings = new CountingQuery(new Dictionary<string, int> { ["a"] = 3, ["b"] = 250 });

        Result<IReadOnlyList<SavedSearchSummary>> result = await new ListSavedSearchesUseCase(store, listings)
            .ExecuteAsync(User, query => query == "c" ? null : new PublishedListingSearchCriteria(TransactionIntents: null) { PublishedAfter = null, Property = new PublishedPropertySearchCriteria(Location: new PublishedPropertyLocationSearchCriteria(query, null)) });

        Assert.True(result.IsSuccess);
        Assert.Equal([3, 99, 0], result.Value.Select(summary => summary.NewListingCount));
        Assert.Equal([false, true, false], result.Value.Select(summary => summary.NewListingCountCapped));
        Assert.All(listings.Seen, criteria => Assert.Equal(seen, criteria.PublishedAfter));
    }

    [Fact]
    public async Task Seen_and_delete_are_scoped_to_the_owner()
    {
        var store = new Store();
        var search = new SavedSearch(Guid.NewGuid(), User, "s", "q", Now.AddDays(-1), Now.AddDays(-1));
        store.Items.Add(search);

        Assert.Equal(SavedSearchErrors.NotFound, (await new MarkSavedSearchSeenUseCase(store, new FakeTimeProvider(Now)).ExecuteAsync(Guid.NewGuid(), search.Id)).Error);
        Assert.True((await new MarkSavedSearchSeenUseCase(store, new FakeTimeProvider(Now)).ExecuteAsync(User, search.Id)).IsSuccess);
        Assert.Equal(Now, store.Items.Single().LastSeenAt);

        Assert.Equal(SavedSearchErrors.NotFound, (await new DeleteSavedSearchUseCase(store).ExecuteAsync(Guid.NewGuid(), search.Id)).Error);
        Assert.True((await new DeleteSavedSearchUseCase(store).ExecuteAsync(User, search.Id)).IsSuccess);
        Assert.Empty(store.Items);
    }

    [Fact]
    public async Task Alert_run_sends_one_summary_per_user_and_respects_the_daily_interval()
    {
        var store = new Store();
        var seen = Now.AddDays(-2);
        store.Items.Add(new SavedSearch(Guid.NewGuid(), User, "a", "a", seen, seen, AlertsEnabled: true));
        store.Items.Add(new SavedSearch(Guid.NewGuid(), User, "b", "b", seen, seen, AlertsEnabled: true));
        store.Items.Add(new SavedSearch(Guid.NewGuid(), User, "off", "c", seen, seen, AlertsEnabled: false));
        Guid quietUser = Guid.NewGuid();
        store.Items.Add(new SavedSearch(Guid.NewGuid(), quietUser, "none", "d", seen, seen, AlertsEnabled: true));
        var listings = new CountingQuery(new Dictionary<string, int> { ["a"] = 2, ["b"] = 3, ["c"] = 50 });
        var notifier = new Notifier();
        var useCase = new SendSavedSearchAlertsUseCase(store, listings, notifier, new FakeTimeProvider(Now));
        SavedSearchCriteriaParser parse = query => new PublishedListingSearchCriteria(Property: new PublishedPropertySearchCriteria(Location: new PublishedPropertyLocationSearchCriteria(query, null)));

        SavedSearchAlertRun first = await useCase.ExecuteAsync(parse, 100);

        Assert.Equal(2, first.UsersChecked);
        Assert.Equal(1, first.AlertsSent);
        Assert.Equal((User, 5), Assert.Single(notifier.Sent));
        Assert.All(store.Items.Where(item => item.UserId == User && item.AlertsEnabled), item => Assert.Equal(Now, item.LastAlertedAt));
        Assert.Null(store.Items.Single(item => item.UserId == quietUser).LastAlertedAt);
        Assert.Equal(Now, store.Checked[quietUser]);

        SavedSearchAlertRun second = await useCase.ExecuteAsync(parse, 100);
        Assert.Equal(0, second.AlertsSent);
        Assert.Single(notifier.Sent);
    }

    [Fact]
    public async Task Capped_alert_runs_reach_every_user_in_turn()
    {
        // Two users with nothing new come first; a capped run used to pick them every time, so the
        // third user, who has a new listing, was never checked (ADR-0092).
        var store = new Store();
        var seen = Now.AddDays(-2);
        Guid quiet1 = Guid.NewGuid(), quiet2 = Guid.NewGuid(), waiting = Guid.NewGuid();
        store.Items.Add(new SavedSearch(Guid.NewGuid(), quiet1, "q1", "none", seen, seen, AlertsEnabled: true));
        store.Items.Add(new SavedSearch(Guid.NewGuid(), quiet2, "q2", "none", seen, seen, AlertsEnabled: true));
        store.Items.Add(new SavedSearch(Guid.NewGuid(), waiting, "w", "new", seen, seen, AlertsEnabled: true));
        var listings = new CountingQuery(new Dictionary<string, int> { ["new"] = 1 });
        var notifier = new Notifier();
        var time = new FakeTimeProvider(Now);
        var useCase = new SendSavedSearchAlertsUseCase(store, listings, notifier, time);
        SavedSearchCriteriaParser parse = query => new PublishedListingSearchCriteria(Property: new PublishedPropertySearchCriteria(Location: new PublishedPropertyLocationSearchCriteria(query, null)));

        SavedSearchAlertRun first = await useCase.ExecuteAsync(parse, 2);
        Assert.Equal((2, 0), (first.UsersChecked, first.AlertsSent));
        Assert.Equal(new Dictionary<Guid, DateTimeOffset> { [quiet1] = Now, [quiet2] = Now }, store.Checked);
        Assert.All(store.Items, item => Assert.Null(item.LastAlertedAt));

        time.Advance(TimeSpan.FromHours(1));
        SavedSearchAlertRun second = await useCase.ExecuteAsync(parse, 2);

        Assert.Equal((2, 1), (second.UsersChecked, second.AlertsSent));
        Assert.Equal((waiting, 1), Assert.Single(notifier.Sent));
        Assert.Equal(Now.AddHours(1), store.Items.Single(item => item.UserId == waiting).LastAlertedAt);
        // The second slot went to the user checked longest ago, not again to both quiet users.
        Assert.Equal(Now.AddHours(1), store.Checked[quiet1]);
        Assert.Equal(Now, store.Checked[quiet2]);
    }

    [Fact]
    public async Task An_alert_that_did_not_go_out_is_sent_later_with_the_same_listings()
    {
        var store = new Store();
        DateTimeOffset seen = Now.AddDays(-3), alerted = Now.AddDays(-2);
        for (int index = 0; index < 4; index++)
            store.Items.Add(new SavedSearch(Guid.NewGuid(), Guid.NewGuid(), "s", "new", seen, seen, AlertsEnabled: true, LastAlertedAt: alerted));
        var notifier = new Notifier { Delivery = MessageDelivery.Deferred };
        var time = new FakeTimeProvider(Now);
        var useCase = new SendSavedSearchAlertsUseCase(store, new CountingQuery(new Dictionary<string, int> { ["new"] = 1 }), notifier, time);
        SavedSearchCriteriaParser parse = query => new PublishedListingSearchCriteria(Property: new PublishedPropertySearchCriteria(Location: new PublishedPropertyLocationSearchCriteria(query, null)));

        // The mail server is at fault after three, and the fourth user is not tried.
        Assert.Equal(new SavedSearchAlertRun(3, 0, Deferred: 3), await useCase.ExecuteAsync(parse, 10));
        Assert.All(store.Items, item => Assert.Equal(alerted, item.LastAlertedAt));
        Assert.Equal(3, store.Checked.Count);

        time.Advance(TimeSpan.FromHours(1));
        notifier.Delivery = MessageDelivery.Sent;
        Assert.Equal(new SavedSearchAlertRun(4, 4), await useCase.ExecuteAsync(parse, 10));
    }

    [Fact]
    public void Alerts_count_from_the_later_of_last_visit_and_last_alert()
    {
        var visited = Now.AddDays(-3);
        var alerted = Now.AddDays(-1);
        var search = new SavedSearch(Guid.NewGuid(), User, "a", "a", visited, visited, AlertsEnabled: true, LastAlertedAt: alerted);
        Assert.Equal(alerted, search.AlertSince);
        Assert.Equal(Now, (search with { LastSeenAt = Now }).AlertSince);
    }

    [Fact]
    public async Task Alerts_toggle_is_owner_scoped()
    {
        var store = new Store();
        var search = new SavedSearch(Guid.NewGuid(), User, "s", "q", Now, Now);
        store.Items.Add(search);
        var useCase = new SetSavedSearchAlertsUseCase(store);

        Assert.Equal(SavedSearchErrors.NotFound, (await useCase.ExecuteAsync(Guid.NewGuid(), search.Id, true)).Error);
        Assert.True((await useCase.ExecuteAsync(User, search.Id, true)).IsSuccess);
        Assert.True(store.Items.Single().AlertsEnabled);
    }

    private static readonly DateTimeOffset Now = new(2026, 11, 21, 10, 0, 0, TimeSpan.Zero);

    private sealed class CountingQuery(Dictionary<string, int> counts) : IPublishedListingQuery
    {
        public List<PublishedListingSearchCriteria> Seen { get; } = [];

        public Task<IReadOnlyList<PublishedListingProjection>> ListPageAsync(int skip, int take, PublishedListingSearchCriteria? criteria = null, CancellationToken cancellationToken = default)
        {
            Seen.Add(criteria!);
            string key = criteria!.Property!.Location!.City!;
            int count = Math.Min(counts.GetValueOrDefault(key), take);
            return Task.FromResult<IReadOnlyList<PublishedListingProjection>>([.. Enumerable.Repeat<PublishedListingProjection>(null!, count)]);
        }
    }

    private sealed class Store : ISavedSearchStore
    {
        public List<SavedSearch> Items { get; } = [];

        /// <summary>When each user was last checked by an alert run.</summary>
        public Dictionary<Guid, DateTimeOffset> Checked { get; } = [];

        public Task<bool> TryAddAsync(SavedSearch search, CancellationToken cancellationToken = default)
        {
            Items.Add(search);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<SavedSearch>> ListAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SavedSearch>>([.. Items.Where(item => item.UserId == userId)]);

        public Task<int> CountAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(item => item.UserId == userId));

        public Task<bool> ExistsWithQueryAsync(Guid userId, string query, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Any(item => item.UserId == userId && item.Query == query));

        public Task<bool> MarkSeenAsync(Guid userId, Guid searchId, DateTimeOffset seenAt, CancellationToken cancellationToken = default)
        {
            int index = Items.FindIndex(item => item.Id == searchId && item.UserId == userId);
            if (index < 0)
                return Task.FromResult(false);

            Items[index] = Items[index] with { LastSeenAt = seenAt };
            return Task.FromResult(true);
        }

        public Task<bool> DeleteAsync(Guid userId, Guid searchId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.RemoveAll(item => item.Id == searchId && item.UserId == userId) == 1);

        public Task<bool> SetAlertsAsync(Guid userId, Guid searchId, bool enabled, CancellationToken cancellationToken = default)
        {
            int index = Items.FindIndex(item => item.Id == searchId && item.UserId == userId);
            if (index < 0)
                return Task.FromResult(false);

            Items[index] = Items[index] with { AlertsEnabled = enabled };
            return Task.FromResult(true);
        }

        public Task StopAlertsAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            for (int index = 0; index < Items.Count; index++)
            {
                if (Items[index].UserId == userId)
                    Items[index] = Items[index] with { AlertsEnabled = false };
            }

            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<Guid>> ListUsersDueForAlertsAsync(DateTimeOffset alertedBefore, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>(
            [
                .. Items.Where(item => item.AlertsEnabled)
                    .GroupBy(item => item.UserId)
                    .Where(group => group.Max(item => item.LastAlertedAt) is not { } last || last < alertedBefore)
                    .Select(group => group.Key)
                    .OrderBy(user => Checked.ContainsKey(user))
                    .ThenBy(user => Checked.GetValueOrDefault(user))
                    .Take(take),
            ]);

        public Task MarkAlertedAsync(Guid userId, DateTimeOffset alertedAt, CancellationToken cancellationToken = default)
        {
            for (int index = 0; index < Items.Count; index++)
            {
                if (Items[index].UserId == userId && Items[index].AlertsEnabled)
                    Items[index] = Items[index] with { LastAlertedAt = alertedAt };
            }

            Checked[userId] = alertedAt;
            return Task.CompletedTask;
        }

        public Task ReturnAlertAsync(IReadOnlyList<SavedSearch> before, DateTimeOffset alertedAt, CancellationToken cancellationToken = default)
        {
            foreach (SavedSearch search in before)
                Items[Items.FindIndex(item => item.Id == search.Id && item.LastAlertedAt == alertedAt)] = search;

            return Task.CompletedTask;
        }

        public Task MarkAlertCheckedAsync(Guid userId, DateTimeOffset checkedAt, CancellationToken cancellationToken = default)
        {
            Checked[userId] = checkedAt;
            return Task.CompletedTask;
        }
    }

    private sealed class Notifier(bool reachable = true) : ISavedSearchAlertNotifier
    {
        public MessageDelivery Delivery { get; set; } = reachable ? MessageDelivery.Sent : MessageDelivery.Unreachable;

        public List<(Guid UserId, int Count)> Sent { get; } = [];

        public Task<MessageDelivery> NotifyAsync(Guid userId, int newListingCount, CancellationToken cancellationToken = default)
        {
            if (Delivery == MessageDelivery.Sent)
                Sent.Add((userId, newListingCount));
            return Task.FromResult(Delivery);
        }
    }
}
