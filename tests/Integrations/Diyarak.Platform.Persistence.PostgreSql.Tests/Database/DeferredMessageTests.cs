using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.SavedSearches;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Messages that did not go out, on a real database (ADR-0297).</summary>
[Collection(DatabaseTests.Name)]
public sealed class DeferredMessageTests(PostgreSqlDatabase database)
{
    // PostgreSQL keeps microseconds.
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeMilliseconds(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

    [PostgreSqlFact]
    public async Task A_returned_notice_gives_way_to_a_newer_decision()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IOwnerNoticeOutbox outbox = scope.ServiceProvider.GetRequiredService<IOwnerNoticeOutbox>();
        Guid quiet = Guid.NewGuid(), decided = Guid.NewGuid();
        await outbox.RecordAsync(quiet, OwnerNoticeKind.ListingSuspended, Now);
        await outbox.RecordAsync(decided, OwnerNoticeKind.ListingSuspended, Now);
        OwnerNotice[] sent = await MineAsync();
        foreach (OwnerNotice notice in sent)
            Assert.True(await outbox.TryCompleteAsync(notice, OwnerNoticeOutcome.Sent, Now));
        await outbox.RecordAsync(decided, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(1));

        foreach (OwnerNotice notice in sent)
            await outbox.ReturnAsync(notice.Id);

        Assert.Equal(
            [(quiet, OwnerNoticeKind.ListingSuspended, Now), (decided, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(1))],
            (await MineAsync()).Select(notice => (notice.SubjectId, notice.Kind, notice.RecordedAt)));

        async Task<OwnerNotice[]> MineAsync() =>
            [.. (await outbox.ListWaitingAsync(1000)).Where(notice => notice.SubjectId == quiet || notice.SubjectId == decided)];
    }

    [PostgreSqlFact]
    public async Task A_returned_alert_is_due_again_since_the_time_before()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        ISavedSearchStore store = scope.ServiceProvider.GetRequiredService<ISavedSearchStore>();
        Guid user = Guid.NewGuid();
        Assert.True(await store.TryAddAsync(new SavedSearch(Guid.NewGuid(), user, "a", $"q={user}", Now.AddDays(-9), Now.AddDays(-9))));
        Assert.True(await store.TryAddAsync(new SavedSearch(Guid.NewGuid(), user, "b", $"q={user}b", Now.AddDays(-9), Now.AddDays(-9))));
        foreach (SavedSearch search in await store.ListAsync(user))
            Assert.True(await store.SetAlertsAsync(user, search.Id, true));
        await store.MarkAlertedAsync(user, Now.AddDays(-2));
        IReadOnlyList<SavedSearch> before = await store.ListAsync(user);

        await store.MarkAlertedAsync(user, Now);
        Assert.DoesNotContain(user, await store.ListUsersDueForAlertsAsync(Now.AddDays(-1), 1000));

        // Another run has marked them since.
        await store.ReturnAlertAsync(before, Now.AddMinutes(-5));
        Assert.All(await store.ListAsync(user), search => Assert.Equal(Now, search.LastAlertedAt));

        await store.ReturnAlertAsync(before, Now);
        Assert.All(await store.ListAsync(user), search => Assert.Equal(Now.AddDays(-2), search.LastAlertedAt));
        Assert.Contains(user, await store.ListUsersDueForAlertsAsync(Now.AddDays(-1), 1000));
    }
}
