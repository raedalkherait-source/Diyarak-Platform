using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Company;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>What a signed-out device may still do, and the version a saved change is answered with (ADR-0162).</summary>
[Collection(DatabaseTests.Name)]
public sealed class AccessAndVersionTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task Signing_a_device_out_ends_its_access_at_once_and_no_other()
    {
        Guid user = Guid.NewGuid(), lost = Guid.NewGuid(), kept = Guid.NewGuid();
        var identity = new ExternalIdentity("https://auth.diyarak.test", user.ToString("D"));
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IUserSessionRepository sessions = scope.ServiceProvider.GetRequiredService<IUserSessionRepository>();
        IIdentityUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();
        await scope.ServiceProvider.GetRequiredService<IPhoneAccountRepository>()
            .AddAsync(new PhoneAccount(PhoneNumber.Create("+963933162162"), user, now), identity);
        await sessions.AddAsync(UserSession.Start(lost, user, new string('a', 64), now));
        await sessions.AddAsync(UserSession.Start(kept, user, new string('b', 64), now));
        Assert.True(await unitOfWork.SaveChangesAsync());
        Assert.Equal(user, await ResolveAsync(identity, lost));

        Assert.True((await new RevokeMySessionUseCase(sessions, unitOfWork, TimeProvider.System).ExecuteAsync(user, lost)).IsSuccess);

        Assert.Null(await ResolveAsync(identity, lost));
        Assert.Equal(user, await ResolveAsync(identity, kept));
        // Tokens without a session, and those that name another provider's session.
        Assert.Equal(user, await ResolveAsync(identity, null));
        Assert.Equal(user, await ResolveAsync(identity, Guid.NewGuid()));

        await sessions.RevokeAllAsync(user, now);
        Assert.Null(await ResolveAsync(identity, kept));
    }

    [PostgreSqlFact]
    public async Task A_saved_change_has_the_version_it_was_stored_under()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, "Aleppo", "حلب");
        var contractor = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", now);
        var project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, "مشروع", null, "Aleppo", "العزيزية", ConstructionStatus.Planned, 5, null, null, null, now);

        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IAgencyRepository agencies = scope.ServiceProvider.GetRequiredService<IAgencyRepository>();
        IContractorRepository contractors = scope.ServiceProvider.GetRequiredService<IContractorRepository>();
        IOffPlanProjectRepository projects = scope.ServiceProvider.GetRequiredService<IOffPlanProjectRepository>();
        Assert.True(await agencies.TryAddAsync(agency));
        Assert.True(await contractors.TryAddAsync(contractor));
        Assert.True(await projects.TryAddAsync(project));

        Assert.True(await agencies.TrySaveAsync(agency, 1));
        Assert.True(await contractors.TrySaveAsync(contractor, 1));
        Assert.True(await projects.TrySaveAsync(project, 1));

        Assert.Equal((2, 2, 2), (agency.Version, contractor.Version, project.Version));
        Assert.Equal(2, (await agencies.FindByIdAsync(agency.Id))!.Version);
        Assert.Equal(2, (await contractors.FindByIdAsync(contractor.Id))!.Version);
        Assert.Equal(2, (await projects.FindByIdAsync(project.Id))!.Version);

        // A change refused because of an old version keeps the version it had.
        Assert.False(await agencies.TrySaveAsync(agency, 1));
        Assert.Equal(2, agency.Version);
    }

    private async Task<Guid?> ResolveAsync(ExternalIdentity identity, Guid? sessionId)
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IExternalIdentityResolver>().ResolveUserIdAsync(identity, sessionId);
    }
}
