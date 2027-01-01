using Diyarak.Market.Application;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class AgencyReportTests(PostgreSqlDatabase database)
{
    private static readonly Guid Moderator = Guid.NewGuid();

    [PostgreSqlFact]
    public async Task A_suspended_agency_disappears_with_its_projects_and_its_badge_until_it_is_back()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IAgencyRepository agencies = services.GetRequiredService<IAgencyRepository>();
        IAgencyReportRepository reports = services.GetRequiredService<IAgencyReportRepository>();
        IOffPlanProjectRepository projects = services.GetRequiredService<IOffPlanProjectRepository>();
        IOwnerNoticeOutbox notices = services.GetRequiredService<IOwnerNoticeOutbox>();
        ModerateAgencyUseCase moderate = Moderation(services);
        var report = new ReportAgencyUseCase(agencies, reports, TimeProvider.System);
        var request = new RequestAgencyReviewUseCase(agencies, TimeProvider.System);
        var close = new CloseMyAgencyUseCase(agencies, services.GetRequiredService<IAgencyClosureStore>());
        var publicProject = new GetPublicOffPlanProjectUseCase(projects, agencies, services.GetRequiredService<IProjectPhotoRepository>());

        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, "Aleppo", "حلب");
        agency.RequestVerification("123");
        agency.Verify(DateTimeOffset.UtcNow);
        Assert.True(await agencies.TryAddAsync(agency));
        (Guid id, Guid owner) = (agency.Id, agency.OwnerUserId);
        IAgencyNameQuery names = services.GetRequiredService<IAgencyNameQuery>();
        Assert.Contains(new NamedAgency(id, "مكتب", "حلب", AgencyVerificationStatus.Verified, false), await names.ListAsync(verifiedOnly: true));
        OffPlanProject project = await AddPublishedProjectAsync(projects, id);

        Assert.Equal(AgencyErrors.NotSuspended, (await request.ExecuteAsync(owner)).Error);
        Assert.True((await report.ExecuteAsync(id, AgencyReportReason.Impersonation, "هذا اسم مكتبي")).IsSuccess);
        ReportedAgency reported = Assert.Single(await FindAsync(AgencyModerationFilter.Reported));
        Assert.Equal((1, "هذا اسم مكتبي"), (reported.ReportCount, reported.LatestReports[0].Comment));
        Assert.Single(await FindAsync(AgencyModerationFilter.Waiting));
        Assert.True(await IsListedAsync());
        Assert.Single(await agencies.FindByOwnersAsync([owner]));

        Assert.True((await moderate.ExecuteAsync(id, Moderator, AgencyModerationAction.Suspend, "الاسم لغيرك")).IsSuccess);
        Assert.Empty(await FindAsync(AgencyModerationFilter.Reported));
        Assert.Empty(await FindAsync(AgencyModerationFilter.Waiting));
        Assert.Equal("الاسم لغيرك", Assert.Single(await FindAsync(AgencyModerationFilter.Suspended)).Agency.SuspensionReason);

        // Visitors see neither the agency nor its projects, and nobody rates or reports it.
        Assert.DoesNotContain(await names.ListAsync(verifiedOnly: true), item => item.Id == id);
        Assert.Contains(await names.ListAsync(verifiedOnly: false), item => item.Id == id && item.IsSuspended);
        Assert.False(await IsListedAsync());
        Assert.Empty(await agencies.FindByOwnersAsync([owner]));
        Assert.Equal(OffPlanProjectErrors.NotFound, (await publicProject.ExecuteAsync(project.Id)).Error);
        Assert.Equal(OffPlanProjectErrors.AgencySuspended, (await new PublishOffPlanProjectUseCase(agencies, projects, new ProjectReviewPolicy(ReviewBeforePublicationMode.Off), TimeProvider.System).ExecuteAsync(owner, project.Id, project.Version, true)).Error);
        Assert.Equal(AgencyErrors.NotFound, (await report.ExecuteAsync(id, AgencyReportReason.Other, null)).Error);
        Assert.Equal(ReviewErrors.SubjectNotFound, (await new CreateReviewUseCase(
            services.GetRequiredService<IReviewRepository>(),
            services.GetRequiredService<IContractorRepository>(),
            agencies,
            TimeProvider.System,
                services.GetRequiredService<IMarketTransactionRunner>()).ExecuteAsync(Guid.NewGuid(), new(id, ReviewSubjectType.Agency, 5, null))).Error);

        // Its owner can neither close it nor ask for the badge, but can ask for another look.
        Agency suspended = (await agencies.FindByIdAsync(id))!;
        Assert.False(suspended.IsVerified);
        Assert.Equal(AgencyErrors.Suspended, (await close.ExecuteAsync(owner, suspended.Version)).Error);
        Assert.Equal(AgencyErrors.InvalidTransition, (await new RequestAgencyVerificationUseCase(agencies).ExecuteAsync(owner, "123", suspended.Version)).Error);
        Assert.True((await request.ExecuteAsync(owner)).IsSuccess);
        Assert.True((await request.ExecuteAsync(owner)).IsSuccess);
        Assert.Single(await FindAsync(AgencyModerationFilter.Waiting));
        Assert.True((await moderate.ExecuteAsync(id, Moderator, AgencyModerationAction.KeepSuspended, "ما زال لغيرك")).IsSuccess);
        Assert.Equal(OwnerNoticeKind.AgencySuspended, await WaitingNoticeAsync());

        Assert.True((await moderate.ExecuteAsync(id, Moderator, AgencyModerationAction.Reinstate)).IsSuccess);
        Assert.True(await IsListedAsync());
        Assert.True((await publicProject.ExecuteAsync(project.Id)).IsSuccess);
        Assert.False((await agencies.FindByIdAsync(id))!.IsVerified);
        Assert.Null(await WaitingNoticeAsync());
        Assert.Equal(AgencyReportErrors.InvalidTransition, (await moderate.ExecuteAsync(id, Moderator, AgencyModerationAction.Reinstate)).Error);
        Assert.Equal(AgencyReportErrors.NoOpenReports, (await moderate.ExecuteAsync(id, Moderator, AgencyModerationAction.DismissReports)).Error);

        IReadOnlyList<ModerationLogItem> log = await services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Agency, id, 10);
        Assert.Equal(
            [ModerationLogAction.AgencyReinstated, ModerationLogAction.AgencyKeptSuspended, ModerationLogAction.AgencySuspended],
            log.Select(item => item.Entry.Action));

        async Task<ReportedAgency[]> FindAsync(AgencyModerationFilter filter) =>
            [.. (await reports.ListAsync(filter, 0, 50)).Items.Where(item => item.Agency.Id == id)];

        async Task<bool> IsListedAsync() =>
            (await projects.ListPublishedAsync(0, 1000, null)).Any(item => item.Id == project.Id);

        async Task<OwnerNoticeKind?> WaitingNoticeAsync() =>
            (await notices.ListWaitingAsync(1000)).SingleOrDefault(notice => notice.SubjectId == id)?.Kind;
    }

    [PostgreSqlFact]
    public async Task Visitors_see_an_agency_after_moderators_have_seen_its_name()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IAgencyRepository agencies = services.GetRequiredService<IAgencyRepository>();
        IAgencyReportRepository reports = services.GetRequiredService<IAgencyReportRepository>();
        IOffPlanProjectRepository projects = services.GetRequiredService<IOffPlanProjectRepository>();
        IOwnerNoticeOutbox notices = services.GetRequiredService<IOwnerNoticeOutbox>();
        ModerateAgencyUseCase moderate = Moderation(services);
        Guid owner = Guid.NewGuid();
        var save = new SaveMyAgencyUseCase(
            agencies,
            services.GetRequiredService<IAgencyNameQuery>(),
            services.GetRequiredService<IMarketTransactionRunner>(),
            new AgencyReviewPolicy(ReviewBeforePublicationMode.NewPublishers),
            TimeProvider.System);

        Agency agency = (await save.ExecuteAsync(owner, new SaveAgencyCommand("مكتب ينتظر", null, null, "حلب", null))).Value;
        OffPlanProject project = await AddPublishedProjectAsync(projects, agency.Id);
        await AssertPublicAsync(false);
        Assert.True(await IsWaitingAsync());
        Assert.Equal(AgencyErrors.NotSuspended, (await new RequestAgencyReviewUseCase(agencies, TimeProvider.System).ExecuteAsync(owner)).Error);

        Assert.True((await moderate.ExecuteAsync(agency.Id, Moderator, AgencyModerationAction.Approve)).IsSuccess);
        await AssertPublicAsync(true);
        Assert.False(await IsWaitingAsync());
        Assert.Equal(OwnerNoticeKind.AgencyApproved, await WaitingNoticeAsync());
        Assert.Equal(AgencyReportErrors.InvalidTransition, (await moderate.ExecuteAsync(agency.Id, Moderator, AgencyModerationAction.Approve)).Error);

        // A new name waits again. Refusing it is taking the agency down, with a reason.
        Agency stored = (await agencies.FindByIdAsync(agency.Id))!;
        Assert.True((await save.ExecuteAsync(owner, new SaveAgencyCommand("اسم مكتب آخر", null, null, "حلب", stored.Version))).IsSuccess);
        await AssertPublicAsync(false);
        Assert.True((await moderate.ExecuteAsync(agency.Id, Moderator, AgencyModerationAction.Suspend, "الاسم لغيرك")).IsSuccess);
        Assert.False(await IsWaitingAsync());
        Assert.Equal(OwnerNoticeKind.AgencySuspended, await WaitingNoticeAsync());
        Assert.Equal(
            [ModerationLogAction.AgencySuspended, ModerationLogAction.AgencyApproved],
            (await services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Agency, agency.Id, 10)).Select(item => item.Entry.Action));

        async Task AssertPublicAsync(bool expected)
        {
            Assert.Equal(expected, (await agencies.FindByOwnersAsync([owner])).Count == 1);
            Assert.Equal(expected, (await projects.ListPublishedAsync(0, 1000, null)).Any(item => item.Id == project.Id));
            Assert.Equal(expected ? [project.Id] : [], (await projects.ListPublishedAsync(0, 1000, null, project.AgencyId)).Select(item => item.Id));
            Assert.Empty(await projects.ListPublishedAsync(0, 1000, "Daraa", project.AgencyId));
            Assert.Equal(expected, (await new GetPublicOffPlanProjectUseCase(projects, agencies, services.GetRequiredService<IProjectPhotoRepository>()).ExecuteAsync(project.Id)).IsSuccess);
        }

        async Task<bool> IsWaitingAsync()
        {
            bool pending = (await reports.ListAsync(AgencyModerationFilter.Pending, 0, 200)).Items.Any(item => item.Agency.Id == agency.Id);
            Assert.Equal(pending, (await reports.ListAsync(AgencyModerationFilter.Waiting, 0, 200)).Items.Any(item => item.Agency.Id == agency.Id));
            return pending;
        }

        async Task<OwnerNoticeKind?> WaitingNoticeAsync() =>
            (await notices.ListWaitingAsync(1000)).SingleOrDefault(notice => notice.SubjectId == agency.Id)?.Kind;
    }

    [PostgreSqlFact]
    public async Task A_suspended_agency_goes_with_its_owners_account_and_another_one_holds_it()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IAgencyRepository agencies = services.GetRequiredService<IAgencyRepository>();
        IAgencyReportRepository reports = services.GetRequiredService<IAgencyReportRepository>();
        IOffPlanProjectRepository projects = services.GetRequiredService<IOffPlanProjectRepository>();
        IAccountErasureStore erasure = services.GetRequiredService<IAccountErasureStore>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, null, "حلب");
        Assert.True(await agencies.TryAddAsync(agency));
        OffPlanProject project = await AddPublishedProjectAsync(projects, agency.Id);

        Assert.Equal(AccountErasureStatus.AgencyOwned, (await erasure.EraseAsync(agency.OwnerUserId)).Status);
        Assert.True((await Moderation(services).ExecuteAsync(agency.Id, Moderator, AgencyModerationAction.Suspend, "سبب")).IsSuccess);
        await reports.AddAsync(new AgencyReport(Guid.NewGuid(), agency.Id, AgencyReportReason.Other, null, now));
        Assert.Equal(AccountErasureStatus.Erased, (await erasure.EraseAsync(agency.OwnerUserId)).Status);

        Assert.Null(await agencies.FindByIdAsync(agency.Id));
        Assert.Null(await projects.FindByIdAsync(project.Id));
        Assert.Equal(0, await reports.CountRecentAsync(agency.Id, now.AddHours(-1)));
        Assert.DoesNotContain(
            await services.GetRequiredService<IOwnerNoticeOutbox>().ListWaitingAsync(1000),
            notice => notice.SubjectId == agency.Id);
    }

    private static ModerateAgencyUseCase Moderation(IServiceProvider services) => new(
        services.GetRequiredService<IAgencyRepository>(),
        services.GetRequiredService<IAgencyReportRepository>(),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        services.GetRequiredService<IOwnerNoticeOutbox>(),
        TimeProvider.System);

    private static async Task<OffPlanProject> AddPublishedProjectAsync(IOffPlanProjectRepository projects, Guid agencyId)
    {
        var project = OffPlanProject.Create(
            Guid.NewGuid(), agencyId, "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, DateTimeOffset.UtcNow);
        project.Publish();
        Assert.True(await projects.TryAddAsync(project));
        return project;
    }
}
