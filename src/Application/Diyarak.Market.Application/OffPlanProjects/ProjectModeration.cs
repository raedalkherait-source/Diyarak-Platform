using System.Globalization;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.OffPlanProjects;

public enum ProjectModerationFilter
{
    /// <summary>Published projects with open reports, the one reported longest ago first.</summary>
    Reported = 1,

    /// <summary>Projects that moderators took down, newest first.</summary>
    Suspended = 2,

    /// <summary>Every published project, newest first.</summary>
    Published = 3,
}

/// <param name="Project">The project.</param>
/// <param name="AgencyName">The agency behind it.</param>
/// <param name="ReportCount">How many open reports it has.</param>
/// <param name="LatestReports">The newest of them, at most <see cref="MaximumReportsShown"/>.</param>
public sealed record ProjectForModeration(OffPlanProject Project, string AgencyName, int ReportCount, IReadOnlyList<ProjectReport> LatestReports)
{
    public const int MaximumReportsShown = 10;
}

public sealed record ProjectModerationPage(IReadOnlyList<ProjectForModeration> Items, bool HasMore);

public interface IProjectReportRepository
{
    public Task AddAsync(ProjectReport report, CancellationToken cancellationToken = default);

    public Task<int> CountRecentAsync(Guid projectId, DateTimeOffset since, CancellationToken cancellationToken = default);

    /// <summary>Deletes the open reports of a project and returns how many there were.</summary>
    public Task<int> DeleteByProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    public Task<ProjectModerationPage> ListAsync(ProjectModerationFilter filter, int skip, int take, CancellationToken cancellationToken = default);
}

public static class ProjectModerationErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation("moderation.project.invalid_request", "The request is invalid.");

    public static Error TooManyReports { get; } =
        Error.Conflict("market.project_report.too_many_reports", "This project has already been reported many times recently.");

    public static Error InvalidTransition { get; } =
        Error.Conflict("moderation.project.invalid_transition", "This decision is not possible in the project's current state.");

    public static Error NoOpenReports { get; } =
        Error.Conflict("moderation.project.no_open_reports", "The project has no open reports.");
}

/// <summary>Anyone can report a published project, as for listings (ADR-0058).</summary>
public sealed class ReportProjectUseCase(IOffPlanProjectRepository projects, IProjectReportRepository reports, TimeProvider timeProvider)
{
    /// <summary>Caps stored reports per project per hour so that one project cannot flood the queue.</summary>
    public const int MaximumReportsPerProjectPerHour = 20;

    public async Task<Result<Guid>> ExecuteAsync(
        Guid projectId,
        ProjectReportReason reason,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty || !Enum.IsDefined(reason) || comment?.Trim() is { Length: > ProjectReport.MaximumCommentLength })
            return Result.Failure<Guid>(ProjectModerationErrors.InvalidRequest);

        if (await projects.FindByIdAsync(projectId, cancellationToken) is not { IsPublished: true })
            return Result.Failure<Guid>(OffPlanProjectErrors.NotFound);

        DateTimeOffset now = timeProvider.GetUtcNow();
        if (await reports.CountRecentAsync(projectId, now.AddHours(-1), cancellationToken) >= MaximumReportsPerProjectPerHour)
            return Result.Failure<Guid>(ProjectModerationErrors.TooManyReports);

        var report = new ProjectReport(Guid.NewGuid(), projectId, reason, comment, now);
        await reports.AddAsync(report, cancellationToken);
        return Result.Success(report.Id);
    }
}

public sealed class ListProjectsForModerationUseCase(IProjectReportRepository reports)
{
    public const int PageSize = 50;

    public const int MaximumPage = 200;

    public async Task<Result<ProjectModerationPage>> ExecuteAsync(
        ProjectModerationFilter filter,
        int page,
        CancellationToken cancellationToken = default)
    {
        if (page is < 1 or > MaximumPage || !Enum.IsDefined(filter))
            return Result.Failure<ProjectModerationPage>(ProjectModerationErrors.InvalidRequest);

        return Result.Success(await reports.ListAsync(filter, (page - 1) * PageSize, PageSize, cancellationToken));
    }
}

public enum ProjectModerationAction
{
    Suspend = 1,
    Reinstate = 2,
    DismissReports = 3,
}

/// <summary>Moderators take a project down, publish it again, or dismiss its reports. The log records each.</summary>
public sealed class ModerateProjectUseCase(
    IOffPlanProjectRepository projects,
    IProjectReportRepository reports,
    IMarketTransactionRunner transactionRunner,
    IModerationLog log,
    TimeProvider timeProvider)
{
    public async Task<Result> ExecuteAsync(
        Guid projectId,
        Guid moderatorUserId,
        ProjectModerationAction action,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        if (projectId == Guid.Empty ||
            moderatorUserId == Guid.Empty ||
            !Enum.IsDefined(action) ||
            (action == ProjectModerationAction.Suspend && reason?.Trim() is not { Length: > 0 and <= OffPlanProject.MaximumSuspensionReasonLength }))
        {
            return Result.Failure(ProjectModerationErrors.InvalidRequest);
        }

        return await transactionRunner.ExecuteAsync(
            async token =>
            {
                OffPlanProject? project = await projects.FindByIdAsync(projectId, token);
                if (project is null)
                    return Result.Failure(OffPlanProjectErrors.NotFound);

                if (action != ProjectModerationAction.DismissReports)
                {
                    long expectedVersion = project.Version;
                    try
                    {
                        if (action == ProjectModerationAction.Suspend)
                            project.Suspend(reason!);
                        else
                            project.Reinstate();
                    }
                    catch (InvalidOperationException)
                    {
                        return Result.Failure(ProjectModerationErrors.InvalidTransition);
                    }
                    catch (ArgumentException)
                    {
                        return Result.Failure(ProjectModerationErrors.InvalidRequest);
                    }

                    if (!await projects.TrySaveAsync(project, expectedVersion, token))
                        return Result.Failure(OffPlanProjectErrors.ConcurrentModification);
                }

                int closed = action == ProjectModerationAction.Reinstate ? 0 : await reports.DeleteByProjectAsync(projectId, token);
                if (action == ProjectModerationAction.DismissReports && closed == 0)
                    return Result.Failure(ProjectModerationErrors.NoOpenReports);

                await log.AppendAsync(
                    ModerationLogEntries.Create(
                        timeProvider.GetUtcNow(),
                        moderatorUserId,
                        action switch
                        {
                            ProjectModerationAction.Suspend => ModerationLogAction.ProjectSuspended,
                            ProjectModerationAction.Reinstate => ModerationLogAction.ProjectReinstated,
                            _ => ModerationLogAction.ProjectReportsDismissed,
                        },
                        ModerationLogSubject.Project,
                        projectId,
                        action == ProjectModerationAction.Suspend ? reason : null,
                        closed == 0 ? null : string.Create(CultureInfo.InvariantCulture, $"resolvedReports={closed}")),
                    token);
                return Result.Success();
            },
            cancellationToken);
    }
}
