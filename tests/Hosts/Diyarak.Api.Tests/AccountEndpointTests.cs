using System.Net;
using System.Text.Json;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Photos;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class AccountEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task Unauthenticated_request_returns_401_and_erases_nothing()
    {
        using var factory = new TestApiFactory(AccountErasureStatus.Erased);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.DeleteAsync("/api/account");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(factory.Erasure.ErasedUsers);
    }

    [Fact]
    public async Task Signed_in_user_deletes_own_account_and_photo_files()
    {
        using var factory = new TestApiFactory(AccountErasureStatus.Erased, "listings/a.jpg");
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync("/api/account");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal([UserId], factory.Erasure.ErasedUsers);
        Assert.Equal(["listings/a.jpg"], factory.Storage.Deleted);
    }

    [Theory]
    [InlineData(AccountErasureStatus.AgencyOwned, "market.account_delete.agency_owned")]
    [InlineData(AccountErasureStatus.ConcurrentModification, "market.account_delete.concurrent_modification")]
    public async Task Refused_deletion_returns_409_with_its_code(AccountErasureStatus status, string code)
    {
        using var factory = new TestApiFactory(status, "listings/a.jpg");
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync("/api/account");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
        Assert.Empty(factory.Storage.Deleted);
    }

    private sealed class TestApiFactory(AccountErasureStatus status, params string[] photoKeys) : TestApiFactoryBase
    {
        public RecordingErasureStore Erasure { get; } = new(new AccountErasure(status, photoKeys));

        public RecordingStorage Storage { get; } = new();

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IAccountErasureStore>();
            services.AddSingleton<IAccountErasureStore>(Erasure);
            services.RemoveAll<IListingPhotoStorage>();
            services.AddSingleton<IListingPhotoStorage>(Storage);
        }
    }

    private sealed class RecordingErasureStore(AccountErasure outcome) : IAccountErasureStore
    {
        public List<Guid> ErasedUsers { get; } = [];

        public Task<AccountErasure> EraseAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            ErasedUsers.Add(userId);
            return Task.FromResult(outcome);
        }
    }

    private sealed class RecordingStorage : IListingPhotoStorage
    {
        public List<string> Deleted { get; } = [];

        public Task SaveAsync(string key, ReadOnlyMemory<byte> content, string contentType, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<Stream?> OpenReadAsync(string key, CancellationToken cancellationToken = default) =>
            Task.FromResult<Stream?>(null);

        public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
        {
            Deleted.Add(key);
            return Task.CompletedTask;
        }
    }
}
