using System.Net;
using System.Text.Json;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class AgencyClosureEndpointTests
{
    private static readonly Guid Owner = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    [Fact]
    public async Task Unauthenticated_request_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.DeleteAsync("/api/market/agency?version=1")).StatusCode);
        Assert.Empty(factory.Closure.Calls);
    }

    [Fact]
    public async Task Owner_closes_own_agency()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.AddAgency(Owner);
        using HttpClient client = factory.ClientFor(Owner);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/agency?version={agency.Version}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal([(agency.Id, agency.Version)], factory.Closure.Calls);
    }

    [Fact]
    public async Task Another_user_cannot_close_the_agency()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.AddAgency(Owner);
        using HttpClient client = factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/agency?version={agency.Version}");

        await AssertProblemAsync(response, HttpStatusCode.NotFound, AgencyErrors.NotFound.Code);
        Assert.Empty(factory.Closure.Calls);
    }

    [Fact]
    public async Task Stale_version_returns_409()
    {
        using var factory = new TestApiFactory();
        Agency agency = factory.AddAgency(Owner);
        using HttpClient client = factory.ClientFor(Owner);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/agency?version={agency.Version + 1}");

        await AssertProblemAsync(response, HttpStatusCode.Conflict, AgencyErrors.ConcurrentModification.Code);
        Assert.Empty(factory.Closure.Calls);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?version=")]
    [InlineData("?version=0")]
    [InlineData("?version=-1")]
    [InlineData("?version=abc")]
    public async Task Missing_or_invalid_version_returns_400(string query)
    {
        using var factory = new TestApiFactory();
        factory.AddAgency(Owner);
        using HttpClient client = factory.ClientFor(Owner);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/agency{query}");

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, AgencyErrors.InvalidRequest.Code);
        Assert.Empty(factory.Closure.Calls);
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly Agencies _agencies = new();

        public RecordingClosureStore Closure { get; } = new();

        public Agency AddAgency(Guid owner)
        {
            Agency agency = Agency.Create(Guid.NewGuid(), owner, "مكتب الشام", null, "Damascus", "دمشق");
            _agencies.Items.Add(agency);
            return agency;
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAgencyRepository>();
            services.AddSingleton<IAgencyRepository>(_agencies);
            services.RemoveAll<IAgencyClosureStore>();
            services.AddSingleton<IAgencyClosureStore>(Closure);
        }
    }

    private sealed class RecordingClosureStore : IAgencyClosureStore
    {
        public List<(Guid AgencyId, long Version)> Calls { get; } = [];

        public Task<bool> TryCloseAsync(Guid agencyId, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Calls.Add((agencyId, expectedVersion));
            return Task.FromResult(true);
        }
    }

    private sealed class Agencies : IAgencyRepository
    {
        public List<Agency> Items { get; } = [];

        public Task<Agency?> FindByIdAsync(Guid agencyId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.Id == agencyId));

        public Task<Agency?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.SingleOrDefault(item => item.OwnerUserId == ownerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByOwnersAsync(IReadOnlyCollection<Guid> ownerUserIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(Items.Where(item => ownerUserIds.Contains(item.OwnerUserId)).ToDictionary(item => item.OwnerUserId));

        public Task<IReadOnlyDictionary<Guid, Agency>> FindByIdsAsync(IReadOnlyCollection<Guid> agencyIds, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<Guid, Agency>>(Items.Where(item => agencyIds.Contains(item.Id)).ToDictionary(item => item.Id));

        public Task<IReadOnlyList<Agency>> ListByStatusAsync(AgencyVerificationStatus status, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Agency>>([.. Items.Where(item => item.VerificationStatus == status)]);

        public Task<bool> TryAddAsync(Agency agency, CancellationToken cancellationToken = default)
        {
            Items.Add(agency);
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Agency agency, long expectedVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
