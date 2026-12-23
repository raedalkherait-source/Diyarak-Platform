using System.Net;
using System.Net.Http.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

/// <summary>Object-level authorization of the agency package moderation endpoints.</summary>
public sealed class AgencyPackageModerationEndpointTests
{
    private static readonly Guid ModeratorId = Guid.Parse("20000000-0000-0000-0000-00000000000a");
    private static readonly Guid OwnerA = Guid.Parse("20000000-0000-0000-0000-00000000000b");
    private static readonly Guid OwnerB = Guid.Parse("20000000-0000-0000-0000-00000000000c");
    private const string ModeratorPhone = "+963911000333";

    [Fact]
    public async Task Revoke_through_another_agency_url_returns_404_and_keeps_package_active()
    {
        using var factory = new TestApiFactory();
        Agency agencyA = factory.SeedAgency(OwnerA);
        Agency agencyB = factory.SeedAgency(OwnerB);
        AgencyPackage packageOfA = factory.SeedPackage(agencyA.Id);

        HttpResponseMessage response = await factory.ClientFor(ModeratorId)
            .DeleteAsync($"/api/moderation/agencies/{agencyB.Id}/packages/{packageOfA.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(factory.Package(packageOfA.Id).IsRevoked);
        Assert.Empty(factory.Log.Entries);
        Assert.Empty(factory.Notices.Decisions);
    }

    [Fact]
    public async Task Revoke_through_owning_agency_url_returns_204()
    {
        using var factory = new TestApiFactory();
        Agency agencyA = factory.SeedAgency(OwnerA);
        AgencyPackage packageOfA = factory.SeedPackage(agencyA.Id);

        HttpResponseMessage response = await factory.ClientFor(ModeratorId)
            .DeleteAsync($"/api/moderation/agencies/{agencyA.Id}/packages/{packageOfA.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(factory.Package(packageOfA.Id).IsRevoked);

        ModerationLogEntry entry = Assert.Single(factory.Log.Entries);
        Assert.Equal((ModerationLogAction.AgencyPackageRevoked, agencyA.Id, ModeratorId), (entry.Action, entry.SubjectId, entry.ModeratorUserId));

        // The owner is told about the package, not the agency (ADR-0096).
        Assert.Equal([(packageOfA.Id, OwnerNoticeKind.AgencyPackageRevoked)], factory.Notices.Decisions);
    }

    [Fact]
    public async Task Agency_owner_cannot_reach_package_moderation_endpoints()
    {
        using var factory = new TestApiFactory();
        Agency agencyA = factory.SeedAgency(OwnerA);
        Agency agencyB = factory.SeedAgency(OwnerB);
        AgencyPackage packageOfA = factory.SeedPackage(agencyA.Id);
        HttpClient ownerB = factory.ClientFor(OwnerB);

        Assert.Equal(HttpStatusCode.Forbidden, (await ownerB.GetAsync("/api/moderation/agencies")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerB.GetAsync($"/api/moderation/agencies/{agencyA.Id}/packages")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerB.PostAsJsonAsync(
            $"/api/moderation/agencies/{agencyB.Id}/packages", new { ListingQuota = 999, DurationDays = 365 })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerB.DeleteAsync(
            $"/api/moderation/agencies/{agencyA.Id}/packages/{packageOfA.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ownerB.PostAsync(
            $"/api/moderation/agencies/{agencyB.Id}/verify", content: null)).StatusCode);
        Assert.False(factory.Package(packageOfA.Id).IsRevoked);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryAgencies _agencies = new();
        private readonly InMemoryPackages _packages = new();

        public Agency SeedAgency(Guid ownerUserId)
        {
            Agency agency = Agency.Create(Guid.NewGuid(), ownerUserId, "Agency " + ownerUserId.ToString("N")[..6], null, null, "Damascus");
            _agencies.Items[agency.Id] = agency;
            return agency;
        }

        public AgencyPackage SeedPackage(Guid agencyId)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            AgencyPackage package = AgencyPackage.Create(Guid.NewGuid(), agencyId, 50, now.AddDays(30), null, now);
            _packages.Items[package.Id] = package;
            return package;
        }

        public AgencyPackage Package(Guid packageId) => _packages.Items[packageId];

        public InMemoryModerationLog Log { get; } = new();

        public RecordingOwnerNoticeOutbox Notices { get; } = new();

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                    ["Authentication:Enabled"] = "true",
                    ["Authentication:Issuer"] = Issuer,
                    ["Authentication:Audience"] = Audience,
                    ["Moderation:ModeratorPhoneNumbers:0"] = ModeratorPhone,
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAgencyRepository>();
            services.AddSingleton<IAgencyRepository>(_agencies);
            services.RemoveAll<IAgencyPackageRepository>();
            services.AddSingleton<IAgencyPackageRepository>(_packages);
            services.RemoveAll<IPublisherPhoneLookup>();
            services.AddSingleton<IPublisherPhoneLookup>(new Phones());
            services.RemoveAll<IModerationLog>();
            services.AddSingleton<IModerationLog>(Log);
            services.RemoveAll<IOwnerNoticeOutbox>();
            services.AddSingleton<IOwnerNoticeOutbox>(Notices);
        }
    }

    private sealed class Phones : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PhoneNumber?>(userId == ModeratorId ? PhoneNumber.Create(ModeratorPhone) : null);
    }

    private sealed class InMemoryPackages : IAgencyPackageRepository
    {
        public Dictionary<Guid, AgencyPackage> Items { get; } = [];

        public Task<AgencyPackage?> FindByIdAsync(Guid packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(packageId));

        public Task<AgencyPackage?> FindActiveByAgencyAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Values.FirstOrDefault(p => p.AgencyId == agencyId && !p.IsRevoked && p.ExpiresAt > now));

        public Task<IReadOnlyList<AgencyPackage>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AgencyPackage>>([.. Items.Values.Where(p => p.AgencyId == agencyId)]);

        public Task AddAsync(AgencyPackage package, CancellationToken cancellationToken = default)
        {
            Items[package.Id] = package;
            return Task.CompletedTask;
        }

        public Task<bool> TrySaveAsync(AgencyPackage package, CancellationToken cancellationToken = default)
        {
            Items[package.Id] = package;
            return Task.FromResult(true);
        }
    }

    private sealed class InMemoryAgencies : IAgencyRepository
    {
        public Dictionary<Guid, Agency> Items { get; } = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Values.FirstOrDefault(a => a.OwnerUserId == ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                Items.Values.Where(a => ownerUserIds.Contains(a.OwnerUserId)).ToDictionary(a => a.OwnerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                Items.Where(kv => agencyIds.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([.. Items.Values.Where(a => a.VerificationStatus == status).Take(take)]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default)
        {
            Items[agency.Id] = agency;
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[agency.Id] = agency;
            return Task.FromResult(true);
        }
    }
}
