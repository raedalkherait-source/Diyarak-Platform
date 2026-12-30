using System.Net;
using System.Text.Json;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Listing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class AccountExportEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset GeneratedAt = new(2026, 12, 21, 23, 59, 0, TimeSpan.Zero);

    [Fact]
    public async Task Unauthenticated_request_returns_401_and_reads_nothing()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync("/api/account/export");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Store.ExportedUsers);
    }

    [Fact]
    public async Task Signed_in_user_downloads_own_data_as_an_uncached_json_attachment()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.GetAsync("/api/account/export");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal([UserId], factory.Store.ExportedUsers);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            "attachment; filename=\"diyarak-data-2026-12-21.json\"",
            Assert.Single(response.Content.Headers.GetValues("Content-Disposition")));

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        JsonElement root = body.RootElement;
        Assert.Equal(UserId, root.GetProperty("userId").GetGuid());
        Assert.Equal("u963911111111@example.test", root.GetProperty("emailAccounts")[0].GetProperty("email").GetString());
        JsonElement listing = root.GetProperty("listings")[0];
        Assert.Equal("published", listing.GetProperty("status").GetString());
        Assert.Equal("بيت للبيع", listing.GetProperty("headline").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("agency").ValueKind);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        public RecordingExportStore Store { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAccountDataExportStore>();
            services.AddSingleton<IAccountDataExportStore>(Store);
        }
    }

    private sealed class RecordingExportStore : IAccountDataExportStore
    {
        public List<Guid> ExportedUsers { get; } = [];

        public Task<AccountDataExport> ExportAsync(Guid userId, DateTimeOffset generatedAt, CancellationToken cancellationToken = default)
        {
            ExportedUsers.Add(userId);
            ExportedListing listing = new(
                Guid.NewGuid(),
                "Property",
                Guid.NewGuid(),
                ListingStatus.Published,
                null,
                null,
                "بيت للبيع",
                "قريب من السوق",
                null,
                null,
                null,
                null,
                false,
                null,
                null,
                null,
                GeneratedAt,
                null,
                true,
                false,
                [],
                [],
                []);
            return Task.FromResult(new AccountDataExport(
                GeneratedAt,
                userId,
                [new ExportedEmailAccount("u963911111111@example.test", GeneratedAt)],
                null,
                [],
                [],
                [listing],
                [],
                [],
                [],
                [],
                [],
                null,
                []));
        }
    }
}
