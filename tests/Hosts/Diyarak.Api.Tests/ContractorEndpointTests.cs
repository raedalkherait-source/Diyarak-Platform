using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ContractorEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task List_public_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/contractors");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.False(body.RootElement.GetProperty("hasMore").GetBoolean());
    }

    [Fact]
    public async Task List_public_returns_published_contractors()
    {
        using var factory = new TestApiFactory();
        factory.SeedPublishedContractor(Guid.NewGuid());
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/public/contractors");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(1, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Get_mine_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/market/contractor");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Get_mine_not_found_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/contractor");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_contractor_returns_201()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/contractor",
            new { Name = "Test Contractor", Governorate = "Damascus", Specialty = "Plumbing", Phone = "+963912345678" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Contractor", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("Plumbing", body.RootElement.GetProperty("specialty").GetString());
        Assert.False(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Create_duplicate_returns_409()
    {
        using var factory = new TestApiFactory();
        factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/contractor",
            new { Name = "Another", Governorate = "Aleppo", Specialty = "Painting", Phone = "+963912345678" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Create_invalid_specialty_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/contractor",
            new { Name = "Test", Governorate = "Damascus", Specialty = "InvalidSpecialty", Phone = "+963912345678" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_mine_after_create_returns_200()
    {
        using var factory = new TestApiFactory();
        factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/market/contractor");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal("Test Contractor", body.RootElement.GetProperty("name").GetString());
    }

    [Fact]
    public async Task Toggle_publish_returns_200()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PutAsJsonAsync(
            $"/api/market/contractor/{contractor.Id}/publish",
            new { Version = 1L, Publish = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.True(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    [Fact]
    public async Task Delete_unpublished_returns_204()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/contractor/{contractor.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_published_returns_400()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedPublishedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/contractor/{contractor.Id}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_non_existing_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/contractor/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Another_user_cannot_update_publish_or_delete_a_contractor()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.SeedContractor(UserId);
        using HttpClient stranger = factory.ClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(
            $"/api/market/contractor/{contractor.Id}",
            new { Version = 1L, Name = "Hijacked", Governorate = "Damascus", Specialty = "Plumbing", Phone = "+963912345678" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync(
            $"/api/market/contractor/{contractor.Id}/publish", new { Version = 1L, Publish = true })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/market/contractor/{contractor.Id}")).StatusCode);

        using HttpClient owner = factory.ClientFor(UserId);
        HttpResponseMessage mine = await owner.GetAsync("/api/market/contractor");
        using JsonDocument body = JsonDocument.Parse(await mine.Content.ReadAsStringAsync());
        Assert.NotEqual("Hijacked", body.RootElement.GetProperty("name").GetString());
        Assert.False(body.RootElement.GetProperty("isPublished").GetBoolean());
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryContractorRepository _contractors = new();

        public Contractor SeedContractor(Guid ownerUserId)
        {
            var contractor = Contractor.Create(
                Guid.NewGuid(), ownerUserId, "Test Contractor", null,
                "Damascus", null, ContractorSpecialty.GeneralConstruction,
                "+963912345678", DateTimeOffset.UtcNow);
            _contractors.Items[contractor.Id] = contractor;
            return contractor;
        }

        public Contractor SeedPublishedContractor(Guid ownerUserId)
        {
            Contractor contractor = SeedContractor(ownerUserId);
            contractor.Publish();
            return contractor;
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IContractorRepository>();
            services.AddSingleton<IContractorRepository>(_contractors);
        }
    }

    private sealed class InMemoryContractorRepository : IContractorRepository
    {
        public Dictionary<Guid, Contractor> Items { get; } = [];

        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(id));

        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Values.FirstOrDefault(c => c.OwnerUserId == ownerUserId));

        public Task<IReadOnlyList<Contractor>> ListPublishedAsync(int offset, int take, string? governorate, ContractorSpecialty? specialty, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Contractor>>([.. Items.Values.Where(c => c.IsPublished).Skip(offset).Take(take)]);

        public Task AddAsync(Contractor contractor, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.CompletedTask;
        }

        public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.FromResult(true);
        }

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            Items.Remove(id);
            return Task.CompletedTask;
        }
    }
}
