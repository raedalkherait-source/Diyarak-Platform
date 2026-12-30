using System.Net;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class AgencyModerationEndpointTests
{
    private static readonly Guid ModeratorId = Guid.Parse("30000000-0000-0000-0000-00000000000a");
    private static readonly Guid OwnerId = Guid.Parse("30000000-0000-0000-0000-00000000000b");
    private const string ModeratorEmail = "u963911000444@example.test";

    [Fact]
    public async Task Search_requires_a_moderator()
    {
        using var factory = new TestApiFactory();

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/agencies/search")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(OwnerId).GetAsync("/api/moderation/agencies/search?q=x")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await factory.ClientFor(OwnerId).GetAsync($"/api/moderation/agencies/{Guid.NewGuid()}")).StatusCode);
        Assert.Empty(factory.Query.Searches);
    }

    [Fact]
    public async Task Search_by_name_returns_owner_email_status_and_active_package()
    {
        using var factory = new TestApiFactory();
        AgencyForModeration agency = factory.Seed("مكتب الشام", "u963944000010@example.test", quota: 50);

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/agencies/search?q=%20%D8%A7%D9%84%D8%B4%D8%A7%D9%85%20&page=2");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(("الشام", (string?)null, 50), Assert.Single(factory.Query.Searches));

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(2, body.RootElement.GetProperty("page").GetInt32());
        Assert.False(body.RootElement.GetProperty("hasMore").GetBoolean());
        JsonElement item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(agency.Agency.Id, item.GetProperty("agencyId").GetGuid());
        Assert.Equal("u963944000010@example.test", item.GetProperty("ownerEmail").GetString());
        Assert.Equal("Verified", item.GetProperty("verificationStatus").GetString());
        Assert.Equal(50, item.GetProperty("activePackage").GetProperty("listingQuota").GetInt32());
    }

    [Fact]
    public async Task Search_with_an_address_matches_the_owner()
    {
        using var factory = new TestApiFactory();

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/agencies/search?q=u963944000010@example.test");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(((string?)null, "u963944000010@example.test", 0), Assert.Single(factory.Query.Searches));
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=201")]
    [InlineData("page=abc")]
    [InlineData("page=-1")]
    public async Task Search_rejects_an_invalid_page(string query)
    {
        using var factory = new TestApiFactory();

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).GetAsync($"/api/moderation/agencies/search?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(factory.Query.Searches);
    }

    [Fact]
    public async Task Search_rejects_overlong_text()
    {
        using var factory = new TestApiFactory();

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).GetAsync($"/api/moderation/agencies/search?q={new string('x', 101)}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_returns_the_agency_or_404()
    {
        using var factory = new TestApiFactory();
        AgencyForModeration agency = factory.Seed("مكتب حلب", null, quota: null);
        HttpClient moderator = factory.ClientFor(ModeratorId);

        HttpResponseMessage response = await moderator.GetAsync($"/api/moderation/agencies/{agency.Agency.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using (JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            Assert.Equal("مكتب حلب", body.RootElement.GetProperty("name").GetString());
            Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("ownerEmail").ValueKind);
            Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("activePackage").ValueKind);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await moderator.GetAsync($"/api/moderation/agencies/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.GetAsync("/api/moderation/agencies/not-a-guid")).StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        public RecordingAgencyQuery Query { get; } = new();

        public AgencyForModeration Seed(string name, string? ownerEmail, int? quota)
        {
            Agency agency = Agency.Restore(
                Guid.NewGuid(), OwnerId, 3, name, null, "Damascus", "دمشق",
                AgencyVerificationStatus.Verified, "REG-1", null, DateTimeOffset.UtcNow);
            AgencyPackage? package = quota is { } value
                ? AgencyPackage.Create(Guid.NewGuid(), agency.Id, value, DateTimeOffset.UtcNow.AddDays(30), null, DateTimeOffset.UtcNow)
                : null;
            var item = new AgencyForModeration(agency, ownerEmail, package);
            Query.Items.Add(item);
            return item;
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                    ["Authentication:Enabled"] = "true",
                    ["Authentication:Issuer"] = Issuer,
                    ["Authentication:Audience"] = Audience,
                    ["Moderation:ModeratorEmails:0"] = ModeratorEmail,
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAgencyModerationQuery>();
            services.AddSingleton<IAgencyModerationQuery>(Query);
            services.RemoveAll<IAccountEmailLookup>();
            services.AddSingleton<IAccountEmailLookup>(new Emails());
        }
    }

    private sealed class Emails : IAccountEmailLookup
    {
        public Task<EmailAddress?> FindEmailAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<EmailAddress?>(userId == ModeratorId ? EmailAddress.Create(ModeratorEmail) : null);
    }

    private sealed class RecordingAgencyQuery : IAgencyModerationQuery
    {
        private readonly Lock _gate = new();

        public List<AgencyForModeration> Items { get; } = [];

        public List<(string? Name, string? Email, int Skip)> Searches { get; } = [];

        public Task<AgencyForModerationPage> SearchAsync(string? nameContains, string? ownerEmail, DateTimeOffset now, int skip, int take, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                Searches.Add((nameContains, ownerEmail, skip));
            return Task.FromResult(new AgencyForModerationPage([.. Items], false));
        }

        public Task<AgencyForModeration?> FindAsync(Guid agencyId, DateTimeOffset now, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.FirstOrDefault(item => item.Agency.Id == agencyId));
    }
}
