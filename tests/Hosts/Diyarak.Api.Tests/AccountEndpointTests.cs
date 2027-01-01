using System.Net;
using System.Text.Json;
using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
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

    [Fact]
    public async Task Deleting_the_account_clears_the_users_reviews_from_the_public_cache()
    {
        using var factory = new TestApiFactory(AccountErasureStatus.Erased);
        using HttpClient visitor = factory.CreateClient();
        string reviews = $"/api/market/public/reviews?subjectId={ReviewUntilErased.SubjectId}";
        Assert.Contains(ReviewUntilErased.Comment, await visitor.GetStringAsync(reviews), StringComparison.Ordinal);

        using HttpClient client = factory.ClientFor(UserId);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync("/api/account")).StatusCode);

        Assert.DoesNotContain(ReviewUntilErased.Comment, await visitor.GetStringAsync(reviews), StringComparison.Ordinal);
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
            services.RemoveAll<IReviewRepository>();
            services.AddSingleton<IReviewRepository>(new ReviewUntilErased(Erasure));
        }
    }

    /// <summary>One review the user wrote, gone once the account is erased.</summary>
    private sealed class ReviewUntilErased(RecordingErasureStore erasure) : IReviewRepository
    {
        public const string Comment = "good work";

        public static readonly Guid SubjectId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

        private readonly Review _review =
            Review.Create(Guid.NewGuid(), UserId, SubjectId, ReviewSubjectType.Contractor, 5, Comment, DateTimeOffset.UtcNow);

        public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Review>>(erasure.ErasedUsers.Count == 0 ? [_review] : []);

        public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TryDeleteAsync(Guid id, CancellationToken cancellationToken = default) => throw new NotSupportedException();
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
