using Diyarak.Market.Application.Payments;

namespace Diyarak.Market.Application.Moderation;

/// <summary>Paid featured time that passes while a listing is suspended (ADR-0274).</summary>
internal static class FeaturedTime
{
    /// <summary>Less than this is not worth a question.</summary>
    private static readonly TimeSpan Minimum = TimeSpan.FromHours(1);

    private const int LogEntries = 100;

    /// <summary>What has passed since the latest suspension of a listing that is still suspended, or zero.</summary>
    public static async Task<TimeSpan> FindPassedAsync(
        IModerationLog log,
        IListingPromotionStore promotions,
        Guid listingId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<ModerationLogItem> history = await log.ListForSubjectAsync(ModerationLogSubject.Listing, listingId, LogEntries, cancellationToken);
        if (history.FirstOrDefault(item => item.Entry.Action == ModerationLogAction.ListingSuspended) is not { } suspension)
            return TimeSpan.Zero;

        TimeSpan passed = await promotions.FindPassedAsync(listingId, suspension.Entry.OccurredAt, now, cancellationToken);
        return passed >= Minimum ? passed : TimeSpan.Zero;
    }
}
