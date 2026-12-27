using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Company;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class OffPlanProjectEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task List_public_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/offplan");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(body.RootElement.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task Get_public_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/offplan/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Contact_of_a_published_project_is_shown_to_anyone_and_not_cached()
    {
        using var factory = new TestApiFactory();
        OffPlanProject project = factory.SeedProject(factory.SeedAgency(UserId).Id);
        using HttpClient visitor = factory.CreateClient();
        using HttpClient owner = factory.ClientFor(UserId);
        string url = $"/api/market/public/offplan/{project.Id}/contact";

        Assert.Equal(HttpStatusCode.NotFound, (await visitor.GetAsync(url)).StatusCode);

        await owner.PutAsJsonAsync($"/api/market/offplan/{project.Id}/publish", new { ExpectedVersion = 1L, Publish = true });
        HttpResponseMessage response = await visitor.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("noindex, nofollow", response.Headers.GetValues("X-Robots-Tag").Single());
        JsonElement contact = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("tel:+963912345678", contact.GetProperty("callUrl").GetString());
        Assert.Equal("https://wa.me/963912345678", contact.GetProperty("whatsAppUrl").GetString());
        Assert.DoesNotContain("912345678", await visitor.GetStringAsync($"/api/market/public/offplan/{project.Id}"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Anyone_reports_a_published_project_but_only_moderators_decide()
    {
        using var factory = new TestApiFactory();
        Guid agencyId = factory.SeedAgency(UserId).Id;
        OffPlanProject draft = factory.SeedProject(agencyId);
        OffPlanProject published = factory.SeedPublishedProject(agencyId);
        using HttpClient visitor = factory.CreateClient();
        using HttpClient owner = factory.ClientFor(UserId);

        Assert.Equal(HttpStatusCode.Accepted, (await visitor.PostAsJsonAsync($"/api/market/public/offplan/{published.Id}/reports", new { reason = "FraudOrScam" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await visitor.PostAsJsonAsync($"/api/market/public/offplan/{published.Id}/reports", new { reason = "7" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await visitor.PostAsJsonAsync($"/api/market/public/offplan/{draft.Id}/reports", new { reason = "Other" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/moderation/projects")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsJsonAsync($"/api/moderation/projects/{published.Id}/suspend", new { note = "سبب" })).StatusCode);
        Assert.True(published.IsPublished);
    }

    [Fact]
    public async Task List_mine_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/offplan");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_mine_without_agency_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/offplan");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_without_agency_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/offplan",
            new { Name = "Test Project", Governorate = "Damascus", District = "Mezzeh", ConstructionStatus = 1, TotalUnits = 50 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_with_agency_returns_201()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/offplan",
            new { Name = "Test Project", Governorate = "Damascus", District = "Mezzeh", ConstructionStatus = 1, TotalUnits = 50 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Project", body.RootElement.GetProperty("name").GetString());
        Assert.False(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Create_with_an_id_in_use_returns_409()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);
        var projectId = Guid.NewGuid();
        var project = new { ProjectId = projectId, Name = "Test Project", Governorate = "Damascus", District = "Mezzeh", ConstructionStatus = 1, TotalUnits = 50 };

        HttpResponseMessage first = await client.PostAsJsonAsync("/api/market/offplan", project);
        HttpResponseMessage second = await client.PostAsJsonAsync("/api/market/offplan", project);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(projectId, (await first.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains("market.offplan.identifier_taken", await second.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Toggle_publish_returns_200()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/market/offplan/{project.Id}/publish",
            new { ExpectedVersion = 1L, Publish = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.True(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Delete_unpublished_returns_204()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/offplan/{project.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_published_returns_409()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedPublishedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/offplan/{project.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        factory.SeedAgency(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/offplan/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task List_mine_after_create_returns_project()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        factory.SeedProject(agency.Id);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/offplan");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(1, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Get_public_published_returns_200()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedPublishedProject(agency.Id);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/offplan/{project.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Project", body.RootElement.GetProperty("name").GetString());
        Assert.True(body.RootElement.TryGetProperty("agency", out _));
    }

    [Fact]
    public async Task Another_agency_owner_cannot_update_publish_or_delete_a_project()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.SeedAgency(UserId);
        OffPlanProject project = factory.SeedProject(agency.Id);
        Guid otherOwner = Guid.NewGuid();
        factory.SeedAgency(otherOwner);
        using HttpClient stranger = factory.ClientFor(otherOwner);

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(
            $"/api/market/offplan/{project.Id}",
            new { ExpectedVersion = project.Version, Name = "Hijacked", Governorate = "Damascus", District = "Mezzeh", ConstructionStatus = 1, TotalUnits = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(
            $"/api/market/offplan/{project.Id}/publish", new { ExpectedVersion = project.Version, Publish = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/market/offplan/{project.Id}")).StatusCode);
        Assert.NotEqual("Hijacked", project.Name);
        Assert.False(project.IsPublished);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryAgencyRepository _agencies = new();
        private readonly InMemoryOffPlanProjectRepository _projects = new();

        public Agency SeedAgency(Guid ownerUserId)
        {
            Agency agency = Agency.Create(Guid.NewGuid(), ownerUserId, "Test Agency", null, "Damascus", "Damascus");
            _agencies.Items[agency.Id] = agency;
            _agencies.ByOwner[ownerUserId] = agency;
            return agency;
        }

        public OffPlanProject SeedProject(Guid agencyId)
        {
            var project = OffPlanProject.Create(
                Guid.NewGuid(), agencyId, "Test Project", null,
                "Damascus", "Mezzeh", ConstructionStatus.Planned,
                50, null, null, null, DateTimeOffset.UtcNow);
            _projects.Items[project.Id] = project;
            return project;
        }

        public OffPlanProject SeedPublishedProject(Guid agencyId)
        {
            OffPlanProject project = SeedProject(agencyId);
            project.Publish();
            return project;
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAgencyRepository>();
            services.AddSingleton<IAgencyRepository>(_agencies);
            services.RemoveAll<IOffPlanProjectRepository>();
            services.AddSingleton<IOffPlanProjectRepository>(_projects);
            services.RemoveAll<IPublisherPhoneLookup>();
            services.AddSingleton<IPublisherPhoneLookup>(new Phones());
        }
    }

    private sealed class Phones : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult(userId == UserId ? PhoneNumber.Create("+963912345678") : null);
    }

    private sealed class InMemoryAgencyRepository : IAgencyRepository
    {
        public Dictionary<Guid, Agency> Items { get; } = [];
        public Dictionary<Guid, Agency> ByOwner { get; } = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(ByOwner.GetValueOrDefault(ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                Items.Values.Where(a => ownerUserIds.Contains(a.OwnerUserId)).ToDictionary(a => a.OwnerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(
                Items.Where(kvp => agencyIds.Contains(kvp.Key)).ToDictionary(kvp => kvp.Key, kvp => kvp.Value));

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default)
        {
            Items[agency.Id] = agency;
            ByOwner[agency.OwnerUserId] = agency;
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[agency.Id] = agency;
            return Task.FromResult(true);
        }
    }

    private sealed class InMemoryOffPlanProjectRepository : IOffPlanProjectRepository
    {
        public Dictionary<Guid, OffPlanProject> Items { get; } = [];

        public Task<OffPlanProject?> FindByIdAsync(Guid projectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(projectId));

        public Task<IReadOnlyList<OffPlanProject>> ListByAgencyAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OffPlanProject>>([.. Items.Values.Where(p => p.AgencyId == agencyId)]);

        public Task<IReadOnlyList<OffPlanProject>> ListPublishedAsync(int offset, int take, string? governorate, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<OffPlanProject>>([.. Items.Values.Where(p => p.IsPublished).Skip(offset).Take(take)]);

        public Task<bool> TryAddAsync(OffPlanProject project, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.TryAdd(project.Id, project));

        public Task<bool> TrySaveAsync(OffPlanProject project, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[project.Id] = project;
            return Task.FromResult(true);
        }

        public Task DeleteAsync(Guid projectId, CancellationToken cancellationToken = default)
        {
            Items.Remove(projectId);
            return Task.CompletedTask;
        }
    }
}
