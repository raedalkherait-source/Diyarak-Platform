using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Diyarak.Platform.Domain.Primitives;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ReviewModerationEndpointTests
{
    private static readonly Guid ModeratorId = Guid.Parse("30000000-0000-0000-0000-00000000000a");
    private static readonly Guid MemberId = Guid.Parse("30000000-0000-0000-0000-00000000000b");
    private const string ModeratorPhone = "+963911000444";

    [Fact]
    public async Task Only_moderators_can_list_and_remove_reviews()
    {
        using var factory = new TestApiFactory();
        Review review = factory.AddReview(Guid.NewGuid(), "تقييم");
        HttpClient member = factory.ClientFor(MemberId);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/moderation/reviews")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsJsonAsync($"/api/moderation/reviews/{review.Id}/remove", new { note = "سبب" })).StatusCode);
        Assert.Single(factory.Reviews.Items);
    }

    [Fact]
    public async Task Moderators_see_reviews_with_the_reviewed_name()
    {
        using var factory = new TestApiFactory();
        Guid agencyId = Guid.NewGuid();
        Review review = factory.AddReview(agencyId, "خدمة سيئة");

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/reviews");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.False(body.RootElement.GetProperty("hasMore").GetBoolean());
        JsonElement item = Assert.Single(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(review.Id, item.GetProperty("reviewId").GetGuid());
        Assert.Equal("agency", item.GetProperty("subjectType").GetString());
        Assert.Equal(agencyId, item.GetProperty("subjectId").GetGuid());
        Assert.Equal("مكتب الاختبار", item.GetProperty("subjectName").GetString());
        Assert.Equal(1, item.GetProperty("rating").GetInt32());
        Assert.Equal("خدمة سيئة", item.GetProperty("comment").GetString());
        Assert.False(item.TryGetProperty("authorUserId", out _));

        Assert.Equal(HttpStatusCode.BadRequest, (await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/reviews?page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/reviews?page=x")).StatusCode);
    }

    [Fact]
    public async Task Removing_needs_a_reason_logs_it_and_clears_the_cached_public_reviews()
    {
        using var factory = new TestApiFactory();
        Guid agencyId = Guid.NewGuid();
        Review review = factory.AddReview(agencyId, "شتائم");
        HttpClient anonymous = factory.CreateClient();
        HttpClient moderator = factory.ClientFor(ModeratorId);

        // Prime the public output cache.
        Assert.Equal(1, await PublicCountAsync(anonymous, agencyId));

        Assert.Equal(HttpStatusCode.BadRequest, (await moderator.PostAsJsonAsync($"/api/moderation/reviews/{review.Id}/remove", new { note = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.PostAsJsonAsync($"/api/moderation/reviews/{Guid.NewGuid()}/remove", new { note = "سبب" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.PostAsJsonAsync("/api/moderation/reviews/not-a-guid/remove", new { note = "سبب" })).StatusCode);
        Assert.Empty(factory.Log.Entries);

        HttpResponseMessage removed = await moderator.PostAsJsonAsync($"/api/moderation/reviews/{review.Id}/remove", new { note = "ألفاظ مسيئة" });

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty(factory.Reviews.Items);
        Assert.Equal(0, await PublicCountAsync(anonymous, agencyId));
        ModerationLogEntry entry = Assert.Single(factory.Log.Entries);
        Assert.Equal((ModerationLogAction.ReviewRemoved, review.Id, ModeratorId, "ألفاظ مسيئة"), (entry.Action, entry.SubjectId, entry.ModeratorUserId, entry.Note));
    }

    private static async Task<int> PublicCountAsync(HttpClient client, Guid subjectId)
    {
        using JsonDocument page = JsonDocument.Parse(await client.GetStringAsync($"/api/market/public/reviews?subjectId={subjectId}"));
        return page.RootElement.GetProperty("items").GetArrayLength();
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        public InMemoryReviews Reviews { get; } = new();

        public InMemoryModerationLog Log { get; } = new();

        public Review AddReview(Guid agencyId, string? comment)
        {
            Review review = Review.Create(Guid.NewGuid(), MemberId, agencyId, ReviewSubjectType.Agency, 1, comment, DateTimeOffset.UtcNow);
            Reviews.Items.Add(review);
            return review;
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
                    ["Moderation:ModeratorPhoneNumbers:0"] = ModeratorPhone,
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IReviewRepository>();
            services.AddSingleton<IReviewRepository>(Reviews);
            services.RemoveAll<IReviewModerationQuery>();
            services.AddSingleton<IReviewModerationQuery>(Reviews);
            services.RemoveAll<IModerationLog>();
            services.AddSingleton<IModerationLog>(Log);
            services.RemoveAll<IPublisherPhoneLookup>();
            services.AddSingleton<IPublisherPhoneLookup>(new Phones());
        }
    }

    private sealed class Phones : IPublisherPhoneLookup
    {
        public Task<PhoneNumber?> FindVerifiedPhoneAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<PhoneNumber?>(userId == ModeratorId ? PhoneNumber.Create(ModeratorPhone) : null);
    }

    private sealed class InMemoryReviews : IReviewRepository, IReviewModerationQuery
    {
        private readonly Lock _gate = new();

        public List<Review> Items { get; } = [];

        public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(Items.Find(review => review.Id == id));
        }

        public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(Items.Find(review => review.AuthorUserId == authorUserId && review.SubjectId == subjectId));
        }

        public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult<IReadOnlyList<Review>>([.. Items.Where(review => review.SubjectId == subjectId).Skip(offset).Take(take)]);
        }

        public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult<(double Average, int Count)?>(null);

        public Task AddAsync(Review review, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                Items.Add(review);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                Items.RemoveAll(review => review.Id == id);
            return Task.CompletedTask;
        }

        public Task<ReviewModerationPage> ListRecentAsync(int skip, int take, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                List<Review> newestFirst = [.. Items.OrderByDescending(review => review.CreatedAt)];
                return Task.FromResult(new ReviewModerationPage(
                    [.. newestFirst.Skip(skip).Take(take).Select(review => new ReviewForModeration(review, "مكتب الاختبار"))],
                    newestFirst.Count > skip + take));
            }
        }
    }
}
