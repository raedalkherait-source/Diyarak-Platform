using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class ProjectModerationTests(PostgreSqlDatabase database)
{
    private static readonly Guid Moderator = Guid.NewGuid();

    [PostgreSqlFact]
    public async Task Reported_projects_are_taken_down_published_again_and_logged()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        (Agency agency, OffPlanProject project) = await AddPublishedProjectAsync(services, "مشروع مبلّغ عنه");
        (_, OffPlanProject other) = await AddPublishedProjectAsync(services, "مشروع آخر");
        IOffPlanProjectRepository projects = services.GetRequiredService<IOffPlanProjectRepository>();
        IProjectReportRepository reports = services.GetRequiredService<IProjectReportRepository>();
        var report = new ReportProjectUseCase(projects, reports, TimeProvider.System);
        var moderate = new ModerateProjectUseCase(
            projects,
            reports,
            services.GetRequiredService<IMarketTransactionRunner>(),
            services.GetRequiredService<IModerationLog>(),
            services.GetRequiredService<IOwnerNoticeOutbox>(),
            TimeProvider.System);

        Assert.True((await report.ExecuteAsync(project.Id, ProjectReportReason.FraudOrScam, "المشروع غير موجود")).IsSuccess);
        Assert.True((await report.ExecuteAsync(project.Id, ProjectReportReason.Other, null)).IsSuccess);
        Assert.True((await report.ExecuteAsync(other.Id, ProjectReportReason.Abandoned, null)).IsSuccess);

        // The one reported first comes first, with its newest report on top.
        ProjectForModeration[] reported = await FindAsync(ProjectModerationFilter.Reported);
        Assert.Equal([project.Id, other.Id], reported.Select(item => item.Project.Id));
        Assert.Equal((agency.Name, 2), (reported[0].AgencyName, reported[0].ReportCount));
        Assert.Equal("المشروع غير موجود", reported[0].LatestReports[1].Comment);

        Assert.True((await moderate.ExecuteAsync(project.Id, Moderator, ProjectModerationAction.Suspend, " إعلان وهمي ")).IsSuccess);
        OffPlanProject suspended = (await projects.FindByIdAsync(project.Id))!;
        Assert.Equal((false, "إعلان وهمي"), (suspended.IsPublished, suspended.SuspensionReason));
        Assert.Equal([other.Id], (await FindAsync(ProjectModerationFilter.Reported)).Select(item => item.Project.Id));
        Assert.Equal([project.Id], (await FindAsync(ProjectModerationFilter.Suspended)).Select(item => item.Project.Id));
        Assert.Equal(OffPlanProjectErrors.NotFound, (await report.ExecuteAsync(project.Id, ProjectReportReason.Other, null)).Error);

        // Its agency can change it, but not publish it.
        var update = new UpdateOffPlanProjectUseCase(services.GetRequiredService<IAgencyRepository>(), projects);
        Assert.True((await update.ExecuteAsync(agency.OwnerUserId, project.Id, suspended.Version, new("اسم جديد", null, "Aleppo", "العزيزية", ConstructionStatus.Planned, 5, null, null, null))).IsSuccess);
        suspended = (await projects.FindByIdAsync(project.Id))!;
        Assert.Equal("إعلان وهمي", suspended.SuspensionReason);
        var publish = new PublishOffPlanProjectUseCase(services.GetRequiredService<IAgencyRepository>(), projects);
        Assert.Equal(OffPlanProjectErrors.InvalidTransition, (await publish.ExecuteAsync(agency.OwnerUserId, project.Id, suspended.Version, true)).Error);

        // Its agency asks for another look, and gets two answers.
        var request = new RequestProjectReviewUseCase(services.GetRequiredService<IAgencyRepository>(), projects, TimeProvider.System);
        Assert.True((await request.ExecuteAsync(agency.OwnerUserId, project.Id)).IsSuccess);
        Assert.Equal(new[] { project.Id, other.Id }.Order(), (await FindAsync(ProjectModerationFilter.Waiting)).Select(item => item.Project.Id).Order());
        Assert.NotNull((await FindAsync(ProjectModerationFilter.Suspended)).Single().Project.ReviewRequestedAt);
        Assert.True((await moderate.ExecuteAsync(project.Id, Moderator, ProjectModerationAction.KeepSuspended, "أرسل الرخصة")).IsSuccess);
        Assert.Equal([other.Id], (await FindAsync(ProjectModerationFilter.Waiting)).Select(item => item.Project.Id));
        Assert.Equal(OwnerNoticeKind.ProjectSuspended, await WaitingNoticeAsync());

        Assert.True((await moderate.ExecuteAsync(project.Id, Moderator, ProjectModerationAction.Reinstate)).IsSuccess);
        Assert.Null(await WaitingNoticeAsync());
        Assert.True((await projects.FindByIdAsync(project.Id))!.IsPublished);
        Assert.Equal(ProjectModerationErrors.InvalidTransition, (await moderate.ExecuteAsync(project.Id, Moderator, ProjectModerationAction.Reinstate)).Error);
        Assert.Equal(ProjectModerationErrors.NoOpenReports, (await moderate.ExecuteAsync(project.Id, Moderator, ProjectModerationAction.DismissReports)).Error);
        Assert.True((await moderate.ExecuteAsync(other.Id, Moderator, ProjectModerationAction.DismissReports)).IsSuccess);
        Assert.Empty(await FindAsync(ProjectModerationFilter.Reported));
        Assert.Contains(other.Id, (await FindAsync(ProjectModerationFilter.Published)).Select(item => item.Project.Id));

        IReadOnlyList<ModerationLogItem> log = await services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Project, project.Id, 10);
        Assert.Equal(
            [(ModerationLogAction.ProjectReinstated, null, null), (ModerationLogAction.ProjectKeptSuspended, "أرسل الرخصة", null), (ModerationLogAction.ProjectSuspended, "إعلان وهمي", "resolvedReports=2")],
            log.Select(item => (item.Entry.Action, item.Entry.Note, item.Entry.Details)));

        async Task<OwnerNoticeKind?> WaitingNoticeAsync() =>
            (await services.GetRequiredService<IOwnerNoticeOutbox>().ListWaitingAsync(1000)).SingleOrDefault(notice => notice.SubjectId == project.Id)?.Kind;

        async Task<ProjectForModeration[]> FindAsync(ProjectModerationFilter filter) =>
            [.. (await reports.ListAsync(filter, 0, 50)).Items.Where(item => item.Project.Id == project.Id || item.Project.Id == other.Id)];
    }

    [PostgreSqlFact]
    public async Task Reports_go_with_their_project()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IOffPlanProjectRepository projects = services.GetRequiredService<IOffPlanProjectRepository>();
        IProjectReportRepository reports = services.GetRequiredService<IProjectReportRepository>();
        (_, OffPlanProject deleted) = await AddPublishedProjectAsync(services, "يُحذف");
        (Agency closing, OffPlanProject closed) = await AddPublishedProjectAsync(services, "يُغلق مكتبه");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await reports.AddAsync(new ProjectReport(Guid.NewGuid(), deleted.Id, ProjectReportReason.Other, null, now));
        await reports.AddAsync(new ProjectReport(Guid.NewGuid(), closed.Id, ProjectReportReason.Other, null, now));
        Assert.Equal(1, await reports.CountRecentAsync(closed.Id, now.AddHours(-1)));

        IOwnerNoticeOutbox notices = services.GetRequiredService<IOwnerNoticeOutbox>();
        await notices.RecordAsync(closed.Id, OwnerNoticeKind.ProjectSuspended, now);

        await projects.DeleteAsync(deleted.Id);
        Assert.True(await services.GetRequiredService<IAgencyClosureStore>().TryCloseAsync(closing.Id, 1));

        Assert.Equal(0, await reports.CountRecentAsync(deleted.Id, now.AddHours(-1)));
        Assert.Equal(0, await reports.CountRecentAsync(closed.Id, now.AddHours(-1)));
        Assert.DoesNotContain(await notices.ListWaitingAsync(1000), notice => notice.SubjectId == closed.Id);
    }

    private static async Task<(Agency Agency, OffPlanProject Project)> AddPublishedProjectAsync(IServiceProvider services, string name)
    {
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب " + name, null, "Aleppo", "حلب");
        var project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, name, null, "Aleppo", "العزيزية", ConstructionStatus.Planned, 5, null, null, null, DateTimeOffset.UtcNow);
        project.Publish();
        Assert.True(await services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency));
        Assert.True(await services.GetRequiredService<IOffPlanProjectRepository>().TryAddAsync(project));
        return (agency, project);
    }
}
