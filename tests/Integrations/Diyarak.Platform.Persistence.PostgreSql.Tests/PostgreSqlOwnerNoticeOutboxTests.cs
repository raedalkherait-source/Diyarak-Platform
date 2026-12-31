using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlOwnerNoticeOutboxTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Decisions_merge_into_the_one_waiting_notice_of_a_listing()
    {
        string database = Guid.NewGuid().ToString();
        Guid listing = Guid.NewGuid();
        Guid other = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            var outbox = new PostgreSqlOwnerNoticeOutbox(context);
            await outbox.RecordAsync(listing, OwnerNoticeKind.ListingSuspended, Now);
            await outbox.RecordAsync(listing, OwnerNoticeKind.ListingKeptSuspended, Now.AddMinutes(5));
            await outbox.RecordAsync(other, OwnerNoticeKind.ListingSuspended, Now.AddMinutes(1));
            await outbox.RecordAsync(other, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(2));
        }

        await using (PlatformDbContext context = Create(database))
        {
            // The suspension absorbed keeping it suspended; reinstating cancelled the other suspension.
            MarketOwnerNoticeRecord waiting = Assert.Single(await context.MarketOwnerNotices.ToListAsync());
            Assert.Equal((listing, (int)OwnerNoticeKind.ListingSuspended, Now, (int?)null), (waiting.SubjectId, waiting.Kind, waiting.RecordedAt, waiting.Outcome));
        }
    }

    [Fact]
    public async Task A_notice_can_be_completed_by_the_run_that_recorded_it()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        var outbox = new PostgreSqlOwnerNoticeOutbox(context);
        await outbox.RecordAsync(Guid.NewGuid(), OwnerNoticeKind.AgencyPackageEnding, Now);

        OwnerNotice notice = Assert.Single(await outbox.ListWaitingAsync(10));

        Assert.True(await outbox.TryCompleteAsync(notice, OwnerNoticeOutcome.Sent, Now));
        Assert.Empty(await outbox.ListWaitingAsync(10));
    }

    [Fact]
    public async Task Agency_and_package_notices_wait_beside_listing_notices_and_a_revoke_cancels_an_unsent_assignment()
    {
        string database = Guid.NewGuid().ToString();
        Guid listing = Guid.NewGuid();
        Guid agency = Guid.NewGuid();
        Guid assignedThenRevoked = Guid.NewGuid();
        Guid assigned = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            var outbox = new PostgreSqlOwnerNoticeOutbox(context);
            await outbox.RecordAsync(listing, OwnerNoticeKind.ListingSuspended, Now);
            await outbox.RecordAsync(agency, OwnerNoticeKind.AgencyVerified, Now.AddMinutes(1));
            await outbox.RecordAsync(assignedThenRevoked, OwnerNoticeKind.AgencyPackageAssigned, Now.AddMinutes(2));
            await outbox.RecordAsync(assigned, OwnerNoticeKind.AgencyPackageAssigned, Now.AddMinutes(3));
            await outbox.RecordAsync(assignedThenRevoked, OwnerNoticeKind.AgencyPackageRevoked, Now.AddMinutes(4));
        }

        await using (PlatformDbContext context = Create(database))
        {
            Assert.Equal(
                [new OwnerNotice(Guid.Empty, listing, OwnerNoticeKind.ListingSuspended, Now),
                 new OwnerNotice(Guid.Empty, agency, OwnerNoticeKind.AgencyVerified, Now.AddMinutes(1)),
                 new OwnerNotice(Guid.Empty, assigned, OwnerNoticeKind.AgencyPackageAssigned, Now.AddMinutes(3))],
                (await new PostgreSqlOwnerNoticeOutbox(context).ListWaitingAsync(10)).Select(notice => notice with { Id = Guid.Empty }));
        }
    }

    [Fact]
    public async Task Waiting_notices_are_listed_oldest_first_and_completed_once()
    {
        string database = Guid.NewGuid().ToString();
        Guid older = Guid.NewGuid();
        Guid newer = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            var outbox = new PostgreSqlOwnerNoticeOutbox(context);
            await outbox.RecordAsync(newer, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(3));
            await outbox.RecordAsync(older, OwnerNoticeKind.ListingSuspended, Now);
        }

        await using (PlatformDbContext context = Create(database))
        {
            var outbox = new PostgreSqlOwnerNoticeOutbox(context);
            IReadOnlyList<OwnerNotice> waiting = await outbox.ListWaitingAsync(10);
            Assert.Equal([older, newer], waiting.Select(notice => notice.SubjectId));
            Assert.Equal([older], (await outbox.ListWaitingAsync(1)).Select(notice => notice.SubjectId));

            Assert.True(await outbox.TryCompleteAsync(waiting[0], OwnerNoticeOutcome.Sent, Now.AddMinutes(10)));
            Assert.False(await outbox.TryCompleteAsync(waiting[0], OwnerNoticeOutcome.Sent, Now.AddMinutes(11)));
            await outbox.SetOutcomeAsync(waiting[0].Id, OwnerNoticeOutcome.Unreachable);

            Assert.Equal([newer], (await outbox.ListWaitingAsync(10)).Select(notice => notice.SubjectId));
        }

        await using (PlatformDbContext context = Create(database))
        {
            MarketOwnerNoticeRecord done = await context.MarketOwnerNotices.SingleAsync(record => record.SubjectId == older);
            Assert.Equal((Now.AddMinutes(10), (int?)OwnerNoticeOutcome.Unreachable), (done.ProcessedAt, done.Outcome));

            // A later decision on the same listing starts a new notice.
            await new PostgreSqlOwnerNoticeOutbox(context).RecordAsync(older, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(20));
            Assert.Equal(2, await context.MarketOwnerNotices.CountAsync(record => record.SubjectId == older));
        }
    }

    [Fact]
    public async Task A_returned_notice_waits_again_as_old_as_it_was_unless_a_newer_decision_waits()
    {
        Guid quiet = Guid.NewGuid(), decided = Guid.NewGuid();
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        var outbox = new PostgreSqlOwnerNoticeOutbox(context);
        await outbox.RecordAsync(quiet, OwnerNoticeKind.ListingSuspended, Now);
        await outbox.RecordAsync(decided, OwnerNoticeKind.ListingSuspended, Now.AddMinutes(1));
        IReadOnlyList<OwnerNotice> sent = await outbox.ListWaitingAsync(10);
        foreach (OwnerNotice notice in sent)
            Assert.True(await outbox.TryCompleteAsync(notice, OwnerNoticeOutcome.Sent, Now.AddMinutes(2)));
        await outbox.RecordAsync(decided, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(3));

        foreach (OwnerNotice notice in sent)
            await outbox.ReturnAsync(notice.Id);

        IReadOnlyList<OwnerNotice> waiting = await outbox.ListWaitingAsync(10);
        Assert.Equal([(quiet, OwnerNoticeKind.ListingSuspended, Now), (decided, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(3))], waiting.Select(notice => (notice.SubjectId, notice.Kind, notice.RecordedAt)));
        Assert.Equal((int)OwnerNoticeOutcome.Outdated, (await context.MarketOwnerNotices.SingleAsync(record => record.Id == sent[1].Id)).Outcome);
        // It can be sent like any other.
        Assert.True(await outbox.TryCompleteAsync(waiting[0], OwnerNoticeOutcome.Sent, Now.AddMinutes(4)));
    }

    [Fact]
    public async Task A_notice_changed_by_a_decision_after_it_was_read_is_not_completed()
    {
        string database = Guid.NewGuid().ToString();
        Guid listing = Guid.NewGuid();
        await using (PlatformDbContext context = Create(database))
            await new PostgreSqlOwnerNoticeOutbox(context).RecordAsync(listing, OwnerNoticeKind.ListingKeptSuspended, Now);

        await using PlatformDbContext worker = Create(database);
        var outbox = new PostgreSqlOwnerNoticeOutbox(worker);
        OwnerNotice read = Assert.Single(await outbox.ListWaitingAsync(10));

        await using (PlatformDbContext decision = Create(database))
            await new PostgreSqlOwnerNoticeOutbox(decision).RecordAsync(listing, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(1));

        Assert.False(await outbox.TryCompleteAsync(read, OwnerNoticeOutcome.Sent, Now.AddMinutes(2)));
        OwnerNotice current = Assert.Single(await outbox.ListWaitingAsync(10));
        Assert.Equal((read.Id, OwnerNoticeKind.ListingReinstated), (current.Id, current.Kind));
    }

    [Fact]
    public async Task A_decision_on_a_notice_completed_meanwhile_starts_a_new_notice()
    {
        string database = Guid.NewGuid().ToString();
        Guid listing = Guid.NewGuid();
        await using (PlatformDbContext context = Create(database))
            await new PostgreSqlOwnerNoticeOutbox(context).RecordAsync(listing, OwnerNoticeKind.ListingSuspended, Now);

        // The worker sends the suspension notice between the decision reading it and saving.
        var interceptor = new BeforeSave(async () =>
        {
            await using PlatformDbContext worker = Create(database);
            var outbox = new PostgreSqlOwnerNoticeOutbox(worker);
            Assert.True(await outbox.TryCompleteAsync(Assert.Single(await outbox.ListWaitingAsync(10)), OwnerNoticeOutcome.Sent, Now.AddMinutes(1)));
        });

        await using (PlatformDbContext decision = Create(database, interceptor))
            await new PostgreSqlOwnerNoticeOutbox(decision).RecordAsync(listing, OwnerNoticeKind.ListingReinstated, Now.AddMinutes(2));

        await using (PlatformDbContext context = Create(database))
        {
            List<MarketOwnerNoticeRecord> notices = await context.MarketOwnerNotices.OrderBy(record => record.RecordedAt).ToListAsync();
            // Without the retry, reinstating would have cancelled a suspension the owner was already told about.
            Assert.Equal(
                [((int)OwnerNoticeKind.ListingSuspended, (int?)OwnerNoticeOutcome.Sent), ((int)OwnerNoticeKind.ListingReinstated, (int?)null)],
                notices.Select(record => (record.Kind, record.Outcome)));
        }
    }

    [Fact]
    public async Task Old_waiting_notices_expire()
    {
        string database = Guid.NewGuid().ToString();
        Guid old = Guid.NewGuid();
        Guid recent = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            var outbox = new PostgreSqlOwnerNoticeOutbox(context);
            await outbox.RecordAsync(old, OwnerNoticeKind.ListingSuspended, Now.AddDays(-4));
            await outbox.RecordAsync(recent, OwnerNoticeKind.ListingSuspended, Now.AddDays(-1));
            Assert.Equal(1, await outbox.ExpireAsync(Now.AddDays(-3), Now));
            Assert.Equal(0, await outbox.ExpireAsync(Now.AddDays(-3), Now));
            Assert.Equal([recent], (await outbox.ListWaitingAsync(10)).Select(notice => notice.SubjectId));
        }

        await using (PlatformDbContext context = Create(database))
        {
            MarketOwnerNoticeRecord expired = await context.MarketOwnerNotices.SingleAsync(record => record.SubjectId == old);
            Assert.Equal((Now, (int?)OwnerNoticeOutcome.Expired), (expired.ProcessedAt, expired.Outcome));
        }
    }

    private static PlatformDbContext Create(string database, IInterceptor? interceptor = null)
    {
        DbContextOptionsBuilder<PlatformDbContext> options = new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database);
        if (interceptor is not null)
            options.AddInterceptors(interceptor);

        return new PlatformDbContext(options.Options);
    }

    /// <summary>Runs an action once, just before the first save.</summary>
    private sealed class BeforeSave(Func<Task> action) : SaveChangesInterceptor
    {
        private Func<Task>? _action = action;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (_action is { } action)
            {
                _action = null;
                await action();
            }

            return result;
        }
    }
}
