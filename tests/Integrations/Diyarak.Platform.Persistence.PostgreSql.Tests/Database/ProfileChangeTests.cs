using Diyarak.Market.Application;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class ProfileChangeTests(PostgreSqlDatabase database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = Now.AddHours(1);

    [PostgreSqlFact]
    public async Task A_changed_contractor_waits_until_a_moderator_accepts_what_they_saw()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IContractorRepository contractors = services.GetRequiredService<IContractorRepository>();
        IContractorReportRepository reports = services.GetRequiredService<IContractorReportRepository>();
        IWaitingWorkQuery work = services.GetRequiredService<IWaitingWorkQuery>();
        AcceptProfileChangesUseCase accept = Accept(services);
        Guid moderator = Guid.NewGuid();

        var created = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "ورشة", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", Now);
        created.Publish();
        Assert.True(await contractors.TryAddAsync(created));
        Guid id = created.Id;
        int waiting = await work.CountAsync();
        Assert.False(await IsListedAsync(ContractorModerationFilter.Changed));

        await ChangeAsync("اسم آخر", Now);
        await ChangeAsync("اسم ثالث", Later);
        Contractor changed = (await contractors.FindByIdAsync(id))!;
        Assert.Equal(new ProfileChanges(ProfileChange.Name, "ورشة", Now, Later), changed.Changes);
        Assert.True(await IsListedAsync(ContractorModerationFilter.Changed));
        Assert.True(await IsListedAsync(ContractorModerationFilter.Waiting));
        Assert.Equal(waiting + 1, await work.CountAsync());

        // A reported one is shown with its reports, and not twice.
        await reports.AddAsync(new ContractorReport(Guid.NewGuid(), id, ContractorReportReason.Other, null, Now));
        Assert.False(await IsListedAsync(ContractorModerationFilter.Changed));
        Assert.True(await IsListedAsync(ContractorModerationFilter.Reported));
        Assert.Equal(waiting + 1, await work.CountAsync());
        await reports.DeleteByContractorAsync(id);

        Assert.Equal(ContractorErrors.ConcurrentModification, (await accept.ExecuteAsync(ModerationLogSubject.Contractor, id, moderator, Now)).Error);
        Assert.True((await accept.ExecuteAsync(ModerationLogSubject.Contractor, id, moderator, Later)).IsSuccess);
        Assert.False(await IsListedAsync(ContractorModerationFilter.Changed));
        Assert.Equal(waiting, await work.CountAsync());

        // The owner had the page open meanwhile, and can still save.
        Assert.Equal(changed.Version, (await contractors.FindByIdAsync(id))!.Version);
        Assert.Equal(
            ModerationLogAction.ContractorChangesAccepted,
            Assert.Single(await services.GetRequiredService<IModerationLog>().ListForSubjectAsync(ModerationLogSubject.Contractor, id, 5)).Entry.Action);

        async Task ChangeAsync(string name, DateTimeOffset at)
        {
            Contractor contractor = (await contractors.FindByIdAsync(id))!;
            contractor.Update(name, null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", at);
            Assert.True(await contractors.TrySaveAsync(contractor, contractor.Version));
        }

        async Task<bool> IsListedAsync(ContractorModerationFilter filter) =>
            (await reports.ListAsync(filter, 0, 1000)).Items.Any(item => item.Contractor.Id == id);
    }

    [PostgreSqlFact]
    public async Task A_changed_project_waits_the_same_way_while_it_is_published()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IOffPlanProjectRepository projects = services.GetRequiredService<IOffPlanProjectRepository>();
        IProjectReportRepository reports = services.GetRequiredService<IProjectReportRepository>();

        var project = OffPlanProject.Create(Guid.NewGuid(), Guid.NewGuid(), "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, Now);
        project.Publish();
        Assert.True(await projects.TryAddAsync(project));
        project.Update("أبراج أخرى", "وصف", "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, Now);
        Assert.True(await projects.TrySaveAsync(project, project.Version));

        Assert.Equal(new ProfileChanges(ProfileChange.Name | ProfileChange.Description, "أبراج", Now, Now), (await projects.FindByIdAsync(project.Id))!.Changes);
        Assert.True(await IsListedAsync(ProjectModerationFilter.Changed));
        Assert.True(await IsListedAsync(ProjectModerationFilter.Waiting));

        project.Unpublish();
        Assert.True(await projects.TrySaveAsync(project, project.Version));
        Assert.False(await IsListedAsync(ProjectModerationFilter.Changed));
        Assert.False(await IsListedAsync(ProjectModerationFilter.Waiting));
        project.Publish();
        Assert.True(await projects.TrySaveAsync(project, project.Version));
        Assert.True(await IsListedAsync(ProjectModerationFilter.Changed));

        Assert.True((await Accept(services).ExecuteAsync(ModerationLogSubject.Project, project.Id, Guid.NewGuid(), Now)).IsSuccess);
        Assert.Null((await projects.FindByIdAsync(project.Id))!.Changes);
        Assert.False(await IsListedAsync(ProjectModerationFilter.Waiting));

        async Task<bool> IsListedAsync(ProjectModerationFilter filter) =>
            (await reports.ListAsync(filter, 0, 1000)).Items.Any(item => item.Project.Id == project.Id);
    }

    private static AcceptProfileChangesUseCase Accept(IServiceProvider services) => new(
        services.GetRequiredService<IProfileChangeStore>(),
        services.GetRequiredService<IMarketTransactionRunner>(),
        services.GetRequiredService<IModerationLog>(),
        TimeProvider.System);
}
