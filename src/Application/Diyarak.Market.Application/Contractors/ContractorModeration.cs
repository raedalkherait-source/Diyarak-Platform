using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Contractors;

public enum ContractorModerationFilter
{
    /// <summary>Published contractors with open reports, the one reported longest ago first.</summary>
    Reported = 1,

    /// <summary>Contractors that moderators took down: first those whose owner asks for another look, the longest waiting first.</summary>
    Suspended = 2,

    /// <summary>Every published contractor, newest first.</summary>
    Published = 3,

    /// <summary>What waits for a decision: reported ones, and those whose owner asks for another look, drafts to publish, and changed ones.</summary>
    Waiting = 4,

    /// <summary>Drafts that wait for their first publication, the longest waiting first (ADR-0202).</summary>
    Pending = 5,

    /// <summary>Published ones that their owners changed, without open reports, the longest waiting first (ADR-0208).</summary>
    Changed = 6,
}

/// <param name="Contractor">The contractor.</param>
/// <param name="ReportCount">How many open reports it has.</param>
/// <param name="LatestReports">The newest of them, at most <see cref="MaximumReportsShown"/>.</param>
/// <param name="PhotoIds">Its photos in their order (ADR-0215).</param>
public sealed record ContractorForModeration(Contractor Contractor, int ReportCount, IReadOnlyList<ContractorReport> LatestReports, IReadOnlyList<Guid> PhotoIds)
{
    public const int MaximumReportsShown = 10;
}

public sealed record ContractorModerationPage(IReadOnlyList<ContractorForModeration> Items, bool HasMore);

public interface IContractorReportRepository
{
    public Task AddAsync(ContractorReport report, CancellationToken cancellationToken = default);

    public Task<int> CountRecentAsync(Guid contractorId, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Deletes the open reports of a contractor and returns how many there were.</summary>
    public Task<int> DeleteByContractorAsync(Guid contractorId, CancellationToken cancellationToken = default);

    public Task<ContractorModerationPage> ListAsync(ContractorModerationFilter filter, int skip, int take, CancellationToken cancellationToken = default);
}

public static class ContractorModerationErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("moderation.contractor.invalid_request", "The request is invalid.");

    public static Error TooManyReports { get; } =
        Error.Conflict("market.contractor_report.too_many_reports", "This contractor has already been reported many times recently.");

    public static Error InvalidTransition { get; } =
        Error.Conflict("moderation.contractor.invalid_transition", "This decision is not possible in the contractor's current state.");

    public static Error NoOpenReports { get; } =
        Error.Conflict("moderation.contractor.no_open_reports", "The contractor has no open reports.");
}

/// <summary>Anyone can report a published contractor, as for listings (ADR-0058).</summary>
public sealed class ReportContractorUseCase(IContractorRepository contractors, IContractorReportRepository reports, TimeProvider timeProvider)
{
    /// <summary>Caps stored reports per contractor per hour so that one contractor cannot flood the queue.</summary>
    public const int MaximumReportsPerContractorPerHour = 20;

    public async Task<Result<Guid>> ExecuteAsync(
        Guid contractorId,
        ContractorReportReason reason,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        if (contractorId == Guid.Empty || !Enum.IsDefined(reason) || comment?.Trim() is { Length: > ContractorReport.MaximumCommentLength })
            return Result.Failure<Guid>(ContractorModerationErrors.InvalidRequest);

        if (await contractors.FindByIdAsync(contractorId, cancellationToken) is not { IsPublished: true })
            return Result.Failure<Guid>(ContractorErrors.NotFound);

        DateTimeOffset now = timeProvider.GetUtcNow();
        if (await reports.CountRecentAsync(contractorId, now.AddHours(-1), cancellationToken) >= MaximumReportsPerContractorPerHour)
            return Result.Failure<Guid>(ContractorModerationErrors.TooManyReports);

        var report = new ContractorReport(Guid.NewGuid(), contractorId, reason, comment, now);
        await reports.AddAsync(report, cancellationToken);
        return Result.Success(report.Id);
    }
}

public sealed class ListContractorsForModerationUseCase(IContractorReportRepository reports)
{
    public const int PageSize = 50;

    public const int MaximumPage = 200;

    public async Task<Result<ContractorModerationPage>> ExecuteAsync(
        ContractorModerationFilter filter,
        int page,
        CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > MaximumPage || !Enum.IsDefined(filter))
            return Result.Failure<ContractorModerationPage>(ContractorModerationErrors.InvalidRequest);

        return Result.Success(await reports.ListAsync(filter, (page - 1) * PageSize, PageSize, cancellationToken));
    }
}

public enum ContractorModerationAction
{
    Suspend = 1,
    Reinstate = 2,
    DismissReports = 3,
    KeepSuspended = 4,
    Approve = 5,
    Reject = 6,
}

/// <summary>
/// Moderators decide on the first publication of a contractor, take it down, keep it down, publish it again, or dismiss its reports. The log records
/// each, and the owner hears of all but the last (ADR-0194).
/// </summary>
public sealed class ModerateContractorUseCase(
    IContractorRepository contractors,
    IContractorReportRepository reports,
    IPublisherPhoneLookup phones,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    IOwnerNoticeOutbox notices,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid contractorId,
        Guid moderatorUserId,
        ContractorModerationAction action,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        if (contractorId == Guid.Empty ||
            moderatorUserId == Guid.Empty ||
            !Enum.IsDefined(action) ||
            (NeedsReason(action) && reason?.Trim() is not { Length: > 0 and <= Contractor.MaximumSuspensionReasonLength }))
        {
            return Result.Failure(ContractorModerationErrors.InvalidRequest);
        }

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                Contractor? contractor = await contractors.FindByIdAsync(contractorId, token);
                if (contractor is null)
                    return Result.Failure(ContractorErrors.NotFound);

                // The number may have changed, on the profile or on the account, after its owner asked.
                if (((action == ContractorModerationAction.Reinstate && contractor.SuspensionReason is not null) ||
                        (action == ContractorModerationAction.Approve && contractor.IsAwaitingApproval)) &&
                    !await ContractorPhone.IsConfirmedAsync(contractor, phones, token))
                {
                    return Result.Failure(ContractorErrors.PhoneNotConfirmed);
                }

                if (action != ContractorModerationAction.DismissReports)
                {
                    long expectedVersion = contractor.Version;
                    try
                    {
                        switch (action)
                        {
                            case ContractorModerationAction.Suspend:
                                contractor.Suspend(reason!);
                                break;
                            case ContractorModerationAction.KeepSuspended:
                                contractor.KeepSuspended(reason!);
                                break;
                            case ContractorModerationAction.Approve:
                                contractor.Approve();
                                break;
                            case ContractorModerationAction.Reject:
                                contractor.Reject(reason!);
                                break;
                            default:
                                contractor.Reinstate();
                                break;
                        }
                    }
                    catch (InvalidOperationException)
                    {
                        return Result.Failure(ContractorModerationErrors.InvalidTransition);
                    }
                    catch (ArgumentException)
                    {
                        return Result.Failure(ContractorModerationErrors.InvalidRequest);
                    }

                    if (!await contractors.TrySaveAsync(contractor, expectedVersion, token))
                        return Result.Failure(ContractorErrors.ConcurrentModification);
                }

                int closed = action is ContractorModerationAction.Suspend or ContractorModerationAction.DismissReports
                    ? await reports.DeleteByContractorAsync(contractorId, token)
                    : 0;
                if (action == ContractorModerationAction.DismissReports && closed == 0)
                    return Result.Failure(ContractorModerationErrors.NoOpenReports);

                DateTimeOffset now = timeProvider.GetUtcNow();
                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        now,
                        moderatorUserId,
                        action switch
                        {
                            ContractorModerationAction.Suspend => ModerationLogAction.ContractorSuspended,
                            ContractorModerationAction.KeepSuspended => ModerationLogAction.ContractorKeptSuspended,
                            ContractorModerationAction.Reinstate => ModerationLogAction.ContractorReinstated,
                            ContractorModerationAction.Approve => ModerationLogAction.ContractorApproved,
                            ContractorModerationAction.Reject => ModerationLogAction.ContractorRejected,
                            _ => ModerationLogAction.ContractorReportsDismissed,
                        },
                        ModerationLogSubject.Contractor,
                        contractorId,
                        NeedsReason(action) ? reason : null,
                        closed == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"resolvedReports={closed}")),
                    token);

                if (action != ContractorModerationAction.DismissReports)
                {
                    await notices.RecordAsync(
                        contractorId,
                        action switch
                        {
                            ContractorModerationAction.Suspend => OwnerNoticeKind.ContractorSuspended,
                            ContractorModerationAction.KeepSuspended => OwnerNoticeKind.ContractorKeptSuspended,
                            ContractorModerationAction.Approve => OwnerNoticeKind.ContractorApproved,
                            ContractorModerationAction.Reject => OwnerNoticeKind.ContractorRejected,
                            _ => OwnerNoticeKind.ContractorReinstated,
                        },
                        now,
                        token);
                }

                return Result.Success();
            },
            cancellationToken);
    }

    private static bool NeedsReason(ContractorModerationAction action) =>
        action is ContractorModerationAction.Suspend or ContractorModerationAction.KeepSuspended or ContractorModerationAction.Reject;
}
