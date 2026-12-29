using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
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
    public async Task An_account_and_its_contractor_profile_move_to_another_number_once()
    {
        Guid user = Guid.NewGuid(), here = Guid.NewGuid(), lost = Guid.NewGuid();
        PhoneNumber old = PhoneNumber.Create("+963933269001"), first = PhoneNumber.Create("+963933269002"), second = PhoneNumber.Create("+963933269003");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var account = new PhoneAccount(old, user, now);
        var identity = new ExternalIdentity("https://auth.diyarak.test", user.ToString("D"));
        var contractor = Contractor.Create(Guid.NewGuid(), user, "مقاول ينتقل", null, "Aleppo", null, ContractorSpecialty.Painting, old.Value, now);

        await using (AsyncServiceScope scope = database.Services.CreateAsyncScope())
        {
            IUserSessionRepository sessions = scope.ServiceProvider.GetRequiredService<IUserSessionRepository>();
            await scope.ServiceProvider.GetRequiredService<IPhoneAccountRepository>().AddAsync(account, identity);
            await sessions.AddAsync(UserSession.Start(here, user, new string('a', 64), now));
            await sessions.AddAsync(UserSession.Start(lost, user, new string('b', 64), now));
            Assert.True(await scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync());
            Assert.True(await scope.ServiceProvider.GetRequiredService<IContractorRepository>().TryAddAsync(contractor));
        }

        // Two devices at the same moment, each with its own new number: one of them wins.
        await using AsyncServiceScope one = database.Services.CreateAsyncScope(), two = database.Services.CreateAsyncScope();
        await one.ServiceProvider.GetRequiredService<IPhoneAccountRepository>().ChangeNumberAsync(account, first);
        await two.ServiceProvider.GetRequiredService<IPhoneAccountRepository>().ChangeNumberAsync(account, second);
        IUserSessionRepository signedIn = one.ServiceProvider.GetRequiredService<IUserSessionRepository>();
        UserSession other = (await signedIn.FindAsync(lost))!;
        other.Revoke(now);
        await signedIn.UpdateAsync(other);
        Assert.True(await one.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync());
        Assert.False(await two.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync());

        await using AsyncServiceScope after = database.Services.CreateAsyncScope();
        IPhoneAccountRepository accounts = after.ServiceProvider.GetRequiredService<IPhoneAccountRepository>();
        Assert.Null(await accounts.FindAsync(old));
        Assert.Null(await accounts.FindAsync(second));
        Assert.Equal(first, (await accounts.FindByUserAsync(user))?.PhoneNumber);
        Assert.Equal(user, await ResolveAsync(identity, here));
        Assert.Null(await ResolveAsync(identity, lost));
        Contractor profile = (await after.ServiceProvider.GetRequiredService<IContractorRepository>().FindByIdAsync(contractor.Id))!;
        Assert.Equal(first.Value, profile.Phone);
        Assert.True(profile.Version > contractor.Version);
    }

    [PostgreSqlFact]
    public async Task A_transfer_waits_once_and_does_not_take_place_when_it_was_stopped()
    {
        Guid user = Guid.NewGuid(), other = Guid.NewGuid();
        PhoneNumber old = PhoneNumber.Create("+963933270001"), next = PhoneNumber.Create("+963933270002");
        DateTimeOffset now = DateTimeOffset.UtcNow, started = now - PhoneTransfer.WaitingPeriod;
        var account = new PhoneAccount(old, user, now);

        await using (AsyncServiceScope before = database.Services.CreateAsyncScope())
        {
            await before.ServiceProvider.GetRequiredService<IPhoneAccountRepository>()
                .AddAsync(account, new ExternalIdentity("https://auth.diyarak.test", user.ToString("D")));
            Assert.True(await before.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>().SaveChangesAsync());
        }

        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IPhoneAccountRepository accounts = scope.ServiceProvider.GetRequiredService<IPhoneAccountRepository>();
        IIdentityUnitOfWork unitOfWork = scope.ServiceProvider.GetRequiredService<IIdentityUnitOfWork>();
        IAccountTransferRepository administrators = scope.ServiceProvider.GetRequiredService<IAccountTransferRepository>();
        IPhoneTransferRepository transfers = scope.ServiceProvider.GetRequiredService<IPhoneTransferRepository>();
        Assert.True(await administrators.TryAddAsync(user, next, started));
        Assert.False(await administrators.TryAddAsync(user, PhoneNumber.Create("+963933270003"), started));
        Assert.False(await administrators.TryAddAsync(other, next, started));
        AccountTransferItem item = Assert.Single(await administrators.ListAsync(now), item => item.UserId == user);
        Assert.Equal((old.Value, next.Value), (item.OldPhoneNumber, item.NewPhoneNumber));
        Assert.DoesNotContain(await administrators.ListAsync(started + PhoneTransfer.Lifetime), item => item.UserId == user);

        // Its owner signs in between reading the transfer and completing it.
        PhoneTransfer transfer = (await transfers.FindForNumberAsync(next))!;
        await accounts.ChangeNumberAsync(account, next);
        await transfers.CompleteAsync(transfer);
        await using (AsyncServiceScope meanwhile = database.Services.CreateAsyncScope())
            await meanwhile.ServiceProvider.GetRequiredService<IPhoneTransferRepository>().StopAsync(user);
        Assert.False(await unitOfWork.SaveChangesAsync());
        Assert.Equal(old, (await accounts.FindByUserAsync(user))?.PhoneNumber);

        Assert.True(await administrators.TryAddAsync(user, next, started));
        await accounts.ChangeNumberAsync(account, next);
        await transfers.CompleteAsync((await transfers.FindForNumberAsync(next))!);
        Assert.True(await unitOfWork.SaveChangesAsync());
        Assert.Equal(next, (await accounts.FindByUserAsync(user))?.PhoneNumber);
        Assert.Null(await transfers.FindForNumberAsync(next));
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
