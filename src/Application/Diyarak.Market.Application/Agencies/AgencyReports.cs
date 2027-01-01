using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Agencies;

public enum AgencyModerationFilter
{
    /// <summary>Agencies that visitors see, with open reports, the one reported longest ago first.</summary>
    Reported = 1,

    /// <summary>Agencies that moderators took down: first those whose owner asks for another look, the longest waiting first.</summary>
    Suspended = 2,

    /// <summary>What waits for a decision: reported ones, those whose owner asks for another look, and those with a new name.</summary>
    Waiting = 3,

    /// <summary>Agencies whose name visitors do not see yet, the longest waiting first (ADR-0203).</summary>
    Pending = 4,
}

/// <param name="Agency">The agency.</param>
/// <param name="ReportCount">How many open reports it has.</param>
/// <param name="LatestReports">The newest of them, at most <see cref="MaximumReportsShown"/>.</param>
public sealed record ReportedAgency(Agency Agency, int ReportCount, IReadOnlyList<AgencyReport> LatestReports)
{
    public const int MaximumReportsShown = 10;
}

public sealed record ReportedAgencyPage(IReadOnlyList<ReportedAgency> Items, bool HasMore);

public interface IAgencyReportRepository
{
    public Task AddAsync(AgencyReport report, CancellationToken cancellationToken = default);

    public Task<int> CountRecentAsync(Guid agencyId, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Deletes the open reports of an agency and returns how many there were.</summary>
    public Task<int> DeleteByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default);

    public Task<ReportedAgencyPage> ListAsync(AgencyModerationFilter filter, int skip, int take, CancellationToken cancellationToken = default);
}

public static class AgencyReportErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("moderation.agency_report.invalid_request", "The request is invalid.");

    public static Error TooManyReports { get; } =
        Error.Conflict("market.agency_report.too_many_reports", "This agency has already been reported many times recently.");

    public static Error InvalidTransition { get; } =
        Error.Conflict("moderation.agency_report.invalid_transition", "This decision is not possible in the agency's current state.");

    public static Error NoOpenReports { get; } =
        Error.Conflict("moderation.agency_report.no_open_reports", "The agency has no open reports.");
}

/// <summary>Anyone can report an agency, as for listings (ADR-0058).</summary>
public sealed class ReportAgencyUseCase(IAgencyRepository agencies, IAgencyReportRepository reports, TimeProvider timeProvider)
{
    /// <summary>Caps stored reports per agency per hour so that one agency cannot flood the queue.</summary>
    public const int MaximumReportsPerAgencyPerHour = 20;

    public async Task<Result<Guid>> ExecuteAsync(
        Guid agencyId,
        AgencyReportReason reason,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        if (agencyId == Guid.Empty || !Enum.IsDefined(reason) || comment?.Trim() is { Length: > AgencyReport.MaximumCommentLength })
            return Result.Failure<Guid>(AgencyReportErrors.InvalidRequest);

        if (await agencies.FindByIdAsync(agencyId, cancellationToken) is not { IsPublic: true })
            return Result.Failure<Guid>(AgencyErrors.NotFound);

        DateTimeOffset now = timeProvider.GetUtcNow();
        if (await reports.CountRecentAsync(agencyId, now.AddHours(-1), cancellationToken) >= MaximumReportsPerAgencyPerHour)
            return Result.Failure<Guid>(AgencyReportErrors.TooManyReports);

        var report = new AgencyReport(Guid.NewGuid(), agencyId, reason, comment, now);
        await reports.AddAsync(report, cancellationToken);
        return Result.Success(report.Id);
    }
}

public sealed class ListReportedAgenciesUseCase(IAgencyReportRepository reports)
{
    public const int PageSize = 50;

    public const int MaximumPage = 200;

    public async Task<Result<ReportedAgencyPage>> ExecuteAsync(
        AgencyModerationFilter filter,
        int page,
        CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > MaximumPage || !Enum.IsDefined(filter))
            return Result.Failure<ReportedAgencyPage>(AgencyReportErrors.InvalidRequest);

        return Result.Success(await reports.ListAsync(filter, (page - 1) * PageSize, PageSize, cancellationToken));
    }
}

public enum AgencyModerationAction
{
    Suspend = 1,
    Reinstate = 2,
    DismissReports = 3,
    KeepSuspended = 4,
    Approve = 5,
}

/// <summary>
/// Moderators agree with the name of an agency, take it down, keep it down, show it again, or dismiss its reports. The log records
/// each, and the owner hears of all but the last (ADR-0196).
/// </summary>
public sealed class ModerateAgencyUseCase(
    IAgencyRepository agencies,
    IAgencyReportRepository reports,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider,
    IPublishingStopStore? stops = null)
{
    public async Task<Result> ExecuteAsync(
        Guid agencyId,
        Guid moderatorUserId,
        AgencyModerationAction action,
        string? reason = null,
        bool tellOwner = true,
        CancellationToken cancellationToken = default)
    {
        if (agencyId == Guid.Empty ||
            moderatorUserId == Guid.Empty ||
            !Enum.IsDefined(action) ||
            (NeedsReason(action) && reason?.Trim() is not { Length: > 0 and <= Agency.MaximumSuspensionReasonLength }))
        {
            return Result.Failure(AgencyReportErrors.InvalidRequest);
        }

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Agency? agency = await agencies.FindByIdAsync(agencyId, token);
                if (agency is null)
                    return Result.Failure(AgencyErrors.NotFound);

                if (action is AgencyModerationAction.Approve or AgencyModerationAction.Reinstate && stops is not null &&
                    await stops.FindAsync(agency.OwnerUserId, token) is not null)
                {
                    return Result.Failure(PublishingStopErrors.OwnerStopped);
                }

                if (action != AgencyModerationAction.DismissReports)
                {
                    long expectedVersion = agency.Version;
                    try
                    {
                        switch (action)
                        {
                            case AgencyModerationAction.Suspend:
                                agency.Suspend(reason!);
                                break;
                            case AgencyModerationAction.KeepSuspended:
                                agency.KeepSuspended(reason!);
                                break;
                            case AgencyModerationAction.Approve:
                                agency.Approve();
                                break;
                            default:
                                agency.Reinstate();
                                break;
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        return Result.Failure(AgencyReportErrors.InvalidTransition);
                    }
                    catch (ArgumentException)
                    {
                        return Result.Failure(AgencyReportErrors.InvalidRequest);
                    }

                    if (!await agencies.TrySaveAsync(agency, expectedVersion, token))
                        return Result.Failure(AgencyErrors.ConcurrentModification);
                }

                int closed = action is AgencyModerationAction.Suspend or AgencyModerationAction.DismissReports
                    ? await reports.DeleteByAgencyAsync(agencyId, token)
                    : 0;
                if (action == AgencyModerationAction.DismissReports && closed == 0)
                    return Result.Failure(AgencyReportErrors.NoOpenReports);

                DateTimeOffset now = timeProvider.GetUtcNow();
                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        now,
                        moderatorUserId,
                        action switch
                        {
                            AgencyModerationAction.Suspend => ModerationLogAction.AgencySuspended,
                            AgencyModerationAction.KeepSuspended => ModerationLogAction.AgencyKeptSuspended,
                            AgencyModerationAction.Reinstate => ModerationLogAction.AgencyReinstated,
                            AgencyModerationAction.Approve => ModerationLogAction.AgencyApproved,
                            _ => ModerationLogAction.AgencyReportsDismissed,
                        },
                        ModerationLogSubject.Agency,
                        agencyId,
                        NeedsReason(action) ? reason : null,
                        closed == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"resolvedReports={closed}")),
                    token);

                if (tellOwner && action != AgencyModerationAction.DismissReports)
                {
                    await notices.RecordAsync(
                        agencyId,
                        action switch
                        {
                            AgencyModerationAction.Suspend => OwnerNoticeKind.AgencySuspended,
                            AgencyModerationAction.KeepSuspended => OwnerNoticeKind.AgencyKeptSuspended,
                            AgencyModerationAction.Approve => OwnerNoticeKind.AgencyApproved,
                            _ => OwnerNoticeKind.AgencyReinstated,
                        },
                        now,
                        token);
                }

                return Result.Success();
            },
            cancellationToken);
    }

    private static bool NeedsReason(AgencyModerationAction action) =>
        action is AgencyModerationAction.Suspend or AgencyModerationAction.KeepSuspended;
}
