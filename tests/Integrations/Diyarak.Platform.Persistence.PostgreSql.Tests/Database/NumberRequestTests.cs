using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Statistics;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>How often visitors ask for the number of a project or a contractor (ADR-0330).</summary>
[Collection(DatabaseTests.Name)]
public sealed class NumberRequestTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task Requests_are_counted_for_others_only_and_go_with_the_page()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        (Agency erased, OffPlanProject suspended) = await AddProjectAsync();
        (_, OffPlanProject deleted) = await AddProjectAsync();
        var contractor = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944330330", now);
        var own = Contractor.Create(Guid.NewGuid(), erased.OwnerUserId, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944330331", now);
        var kept = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944330332", now);
        foreach (Contractor added in new[] { contractor, own, kept })
            Assert.True(await InScopeAsync(services => services.GetRequiredService<IContractorRepository>().TryAddAsync(added)));

        Guid[] pages = [suspended.Id, deleted.Id, contractor.Id, own.Id, kept.Id];
        foreach (Guid page in pages)
        {
            Guid owner = Guid.NewGuid();
            await CountAsync(page, owner, visitor: null);
            await CountAsync(page, owner, visitor: Guid.NewGuid());
            await CountAsync(page, owner, visitor: owner);
        }

        Assert.Equal(pages.Order().Select(page => (page, 2)), (await SumAsync(pages)).OrderBy(pair => pair.Key).Select(pair => (pair.Key, pair.Value)));

        Assert.NotNull(await InScopeAsync(async services =>
        {
            IContractorRepository contractors = services.GetRequiredService<IContractorRepository>();
            return await contractors.TryDeleteAsync(contractor.Id, (await contractors.FindByIdAsync(contractor.Id))!.Version);
        }));
        await InScopeAsync(services => services.GetRequiredService<IOffPlanProjectRepository>().DeleteAsync(deleted.Id));
        await InScopeAsync(async services =>
        {
            IAgencyRepository agencies = services.GetRequiredService<IAgencyRepository>();
            Agency agency = (await agencies.FindByIdAsync(erased.Id))!;
            agency.Suspend("سبب");
            return await agencies.TrySaveAsync(agency, agency.Version);
        });
        await InScopeAsync(services => services.GetRequiredService<IAccountErasureStore>().EraseAsync(erased.OwnerUserId));

        Assert.Equal([kept.Id], (await SumAsync(pages)).Keys);
    }

    private async Task<(Agency Agency, OffPlanProject Project)> AddProjectAsync()
    {
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, "Aleppo", "حلب");
        var project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, DateTimeOffset.UtcNow);
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency)));
        Assert.True(await InScopeAsync(services => services.GetRequiredService<IOffPlanProjectRepository>().TryAddAsync(project)));
        return (agency, project);
    }

    private Task<bool> CountAsync(Guid page, Guid owner, Guid? visitor) =>
        InScopeAsync(async services =>
        {
            await Counter(services).CountAsync(page, owner, visitor);
            return true;
        });

    private Task<IReadOnlyDictionary<Guid, int>> SumAsync(Guid[] pages) => InScopeAsync(services => Counter(services).SumAsync(pages));

    private static NumberRequestCounter Counter(IServiceProvider services) =>
        new(services.GetRequiredService<IListingStatisticsStore>(), TimeProvider.System);

    private async Task<T> InScopeAsync<T>(Func<IServiceProvider, Task<T>> work)
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        return await work(scope.ServiceProvider);
    }
}
