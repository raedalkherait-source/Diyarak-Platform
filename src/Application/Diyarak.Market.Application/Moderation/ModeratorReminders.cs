using Diyarak.Market.Application.Statistics;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.Moderation;

/// <summary>Counts what waits for a moderator (ADR-0207).</summary>
public interface IWaitingWorkQuery
{
    /// <summary>Listings, agencies, projects, contractors, payments, reviews and messages, each counted once.</summary>
    public Task<int> CountAsync(CancellationToken cancellationToken = default);
}

/// <summary>Remembers the last day on which moderators were reminded.</summary>
public interface IModeratorReminderStore
{
    public Task<bool> WasRemindedAsync(DateOnly day, CancellationToken cancellationToken = default);

    /// <returns>Whether this call took the day; false when another instance did.</returns>
    public Task<bool> TryClaimAsync(DateOnly day, CancellationToken cancellationToken = default);
}

public interface IModeratorReminderSender
{
    /// <returns>Whether the message went out. A failure is logged and does not stop the others.</returns>
    public Task<bool> SendAsync(EmailAddress email, int waiting, CancellationToken cancellationToken = default);
}

/// <param name="Waiting">How much waits.</param>
/// <param name="Sent">How many moderators were told.</param>
/// <param name="Failed">How many messages did not go out.</param>
public sealed record ModeratorReminderRun(int Waiting, int Sent, int Failed);

/// <summary>Tells every moderator, once a day at most, that something waits for them (ADR-0207).</summary>
public sealed class RemindModeratorsUseCase(
    IWaitingWorkQuery work,
    IModeratorReminderStore reminders,
    IModeratorRepository moderators,
    IConfiguredModerators configured,
    IModeratorReminderSender sender,
    TimeProvider timeProvider)
{
    /// <returns>Null when nobody was to be told.</returns>
    public async Task<ModeratorReminderRun?> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        DateOnly today = StatisticsCalendar.Today(timeProvider.GetUtcNow());
        if (await reminders.WasRemindedAsync(today, cancellationToken))
            return null;

        int waiting = await work.CountAsync(cancellationToken);
        if (waiting == 0)
            return null;

        IReadOnlyList<ModeratorItem> added = await moderators.ListAsync(cancellationToken);
        EmailAddress[] emails = [.. configured.Emails
            .Concat(added.Select(item => item.Email))
            .Distinct(StringComparer.Ordinal)
            .Select(address => EmailAddress.TryCreate(address, out EmailAddress? email) ? email : null)
            .OfType<EmailAddress>()];

        // Before sending, so that a crash never sends twice: each message is a paid email.
        if (emails.Length == 0 || !await reminders.TryClaimAsync(today, cancellationToken))
            return null;

        int sent = 0;
        foreach (EmailAddress email in emails)
        {
            if (await sender.SendAsync(email, waiting, cancellationToken))
                sent++;
        }

        return new ModeratorReminderRun(waiting, sent, emails.Length - sent);
    }
}
