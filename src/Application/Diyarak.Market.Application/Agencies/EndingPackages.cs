using Diyarak.Market.Application.Moderation;

namespace Diyarak.Market.Application.Agencies;

/// <summary>Finds packages whose owners should hear that they end (ADR-0163).</summary>
public interface IEndingPackageQuery
{
    /// <summary>
    /// Packages that end between <paramref name="now"/> and <paramref name="endingBefore"/>, were assigned
    /// before <paramref name="assignedBefore"/>, are not outlasted by one with at least the same quota, and whose owner was
    /// not told yet; first to end first.
    /// </summary>
    public Task<IReadOnlyList<Guid>> ListUnannouncedAsync(
        DateTimeOffset now,
        DateTimeOffset endingBefore,
        DateTimeOffset assignedBefore,
        int take,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Leaves a notice for the owner of an agency a week before its package ends, once for each package
/// (ADR-0163). A package of a week or less gets none: its assignment has just said when it ends.
/// </summary>
public sealed class AnnounceEndingPackagesUseCase(
    IEndingPackageQuery packages,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    public static TimeSpan Notice { get; } = TimeSpan.FromDays(7);

    /// <returns>How many notices were left.</returns>
    public async Task<int> ExecuteAsync(int maximumPackages, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximumPackages);

        DateTimeOffset now = timeProvider.GetUtcNow();
        IReadOnlyList<Guid> ending =
            await packages.ListUnannouncedAsync(now, now + Notice, now - Notice, maximumPackages, cancellationToken);

        foreach (Guid packageId in ending)
            await notices.RecordAsync(packageId, OwnerNoticeKind.AgencyPackageEnding, now, cancellationToken);

        return ending.Count;
    }
}
