using Diyarak.Market.Application.Moderation;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests;

public sealed class PostgreSqlModerationLogTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 22, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Appended_entries_are_listed_newest_first_with_the_moderators_email()
    {
        string database = Guid.NewGuid().ToString();
        Guid moderator = Guid.NewGuid();
        Guid deletedModerator = Guid.NewGuid();
        Guid listing = Guid.NewGuid();

        await using (PlatformDbContext context = Create(database))
        {
            context.EmailAccounts.Add(new EmailAccountRecord { Email = "u963911000001@example.test", UserId = moderator, CreatedAt = Now });
            await context.SaveChangesAsync();

            var log = new PostgreSqlModerationLog(context);
            await log.AppendAsync(ModerationLogEntries.Create(Now, deletedModerator, ModerationLogAction.AgencyVerified, ModerationLogSubject.Agency, Guid.NewGuid()));
            await log.AppendAsync(ModerationLogEntries.Create(Now.AddMinutes(5), moderator, ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, listing, "احتيال", "resolvedReports=2"));
        }

        ModerationLogPage page;
        await using (PlatformDbContext context = Create(database))
            page = await new PostgreSqlModerationLog(context).ListAsync(0, 10);

        Assert.False(page.HasMore);
        Assert.Equal(2, page.Items.Count);

        ModerationLogItem newest = page.Items[0];
        Assert.Equal("u963911000001@example.test", newest.ModeratorEmail);
        Assert.Equal((ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, listing), (newest.Entry.Action, newest.Entry.SubjectType, newest.Entry.SubjectId));
        Assert.Equal(("احتيال", "resolvedReports=2"), (newest.Entry.Note, newest.Entry.Details));
        Assert.Equal(Now.AddMinutes(5), newest.Entry.OccurredAt);

        // A moderator whose account was deleted keeps their entries, without an email address.
        Assert.Equal(deletedModerator, page.Items[1].Entry.ModeratorUserId);
        Assert.Null(page.Items[1].ModeratorEmail);
    }

    [Fact]
    public async Task Listing_pages_and_reports_whether_older_entries_exist()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        var log = new PostgreSqlModerationLog(context);
        for (int minute = 0; minute < 5; minute++)
            await log.AppendAsync(ModerationLogEntries.Create(Now.AddMinutes(minute), Guid.NewGuid(), ModerationLogAction.PaymentConfirmed, ModerationLogSubject.PaymentOrder, Guid.NewGuid()));

        ModerationLogPage first = await log.ListAsync(0, 2);
        ModerationLogPage last = await log.ListAsync(4, 2);

        Assert.True(first.HasMore);
        Assert.Equal([Now.AddMinutes(4), Now.AddMinutes(3)], first.Items.Select(item => item.Entry.OccurredAt));
        Assert.False(last.HasMore);
        Assert.Equal([Now], last.Items.Select(item => item.Entry.OccurredAt));
    }

    [Fact]
    public async Task Subject_history_lists_only_that_subjects_latest_entries_newest_first()
    {
        await using PlatformDbContext context = Create(Guid.NewGuid().ToString());
        Guid moderator = Guid.NewGuid();
        context.EmailAccounts.Add(new EmailAccountRecord { Email = "u963911000001@example.test", UserId = moderator, CreatedAt = Now });
        await context.SaveChangesAsync();

        var log = new PostgreSqlModerationLog(context);
        Guid listing = Guid.NewGuid();
        await log.AppendAsync(ModerationLogEntries.Create(Now, moderator, ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, listing, "صور مضللة"));
        await log.AppendAsync(ModerationLogEntries.Create(Now.AddMinutes(1), moderator, ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, Guid.NewGuid()));
        // Same identifier, different kind of subject: not part of the listing's history.
        await log.AppendAsync(ModerationLogEntries.Create(Now.AddMinutes(2), moderator, ModerationLogAction.AgencyVerified, ModerationLogSubject.Agency, listing));
        await log.AppendAsync(ModerationLogEntries.Create(Now.AddMinutes(3), moderator, ModerationLogAction.ListingReinstated, ModerationLogSubject.Listing, listing));
        await log.AppendAsync(ModerationLogEntries.Create(Now.AddMinutes(4), moderator, ModerationLogAction.ListingReportsDismissed, ModerationLogSubject.Listing, listing));

        IReadOnlyList<ModerationLogItem> history = await log.ListForSubjectAsync(ModerationLogSubject.Listing, listing, 10);
        IReadOnlyList<ModerationLogItem> latest = await log.ListForSubjectAsync(ModerationLogSubject.Listing, listing, 2);

        Assert.Equal(
            [ModerationLogAction.ListingReportsDismissed, ModerationLogAction.ListingReinstated, ModerationLogAction.ListingSuspended],
            history.Select(item => item.Entry.Action));
        Assert.All(history, item => Assert.Equal("u963911000001@example.test", item.ModeratorEmail));
        Assert.Equal("صور مضللة", history[^1].Entry.Note);
        Assert.Equal([Now.AddMinutes(4), Now.AddMinutes(3)], latest.Select(item => item.Entry.OccurredAt));
    }

    private static PlatformDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<PlatformDbContext>().UseInMemoryDatabase(database).Options);
}
