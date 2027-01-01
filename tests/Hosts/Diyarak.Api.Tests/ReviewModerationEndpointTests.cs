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
    private const string ModeratorEmail = "u963911000444@example.test";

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
        Assert.Equal(MemberId, item.GetProperty("authorUserId").GetGuid());
        Assert.False(item.GetProperty("authorIsStopped").GetBoolean());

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

    [Fact]
    public async Task Anyone_can_report_a_review_once_it_exists()
    {
        using var factory = new TestApiFactory();
        Review review = factory.AddReview(Guid.NewGuid(), "رقمي 0944000000");
        HttpClient anonymous = factory.CreateClient();

        HttpResponseMessage accepted = await anonymous.PostAsJsonAsync(
            $"/api/market/public/reviews/{review.Id}/reports",
            new { reason = "PersonalInformation", comment = "  فيه رقم هاتفي  " });

        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        Assert.Equal("no-store", accepted.Headers.CacheControl?.ToString());
        ReviewReport report = Assert.Single(factory.Reviews.Reports);
        Assert.Equal((review.Id, ReviewReportReason.PersonalInformation, "فيه رقم هاتفي"), (report.ReviewId, report.Reason, report.Comment));

        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync($"/api/market/public/reviews/{review.Id}/reports", new { reason = "Nope" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync($"/api/market/public/reviews/{review.Id}/reports", new { reason = "fake" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await anonymous.PostAsJsonAsync("/api/market/public/reviews/not-a-guid/reports", new { reason = "Fake" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.PostAsJsonAsync($"/api/market/public/reviews/{Guid.NewGuid()}/reports", new { reason = "Fake" })).StatusCode);
        Assert.Single(factory.Reviews.Reports);
    }

    [Fact]
    public async Task A_review_reported_many_times_this_hour_answers_429()
    {
        using var factory = new TestApiFactory();
        Review review = factory.AddReview(Guid.NewGuid(), null);
        for (int i = 0; i < ReportReviewUseCase.MaximumReportsPerReviewPerHour; i++)
            factory.Reviews.Reports.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Fake, null, DateTimeOffset.UtcNow));

        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync($"/api/market/public/reviews/{review.Id}/reports", new { reason = "Fake" });

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task Only_moderators_can_list_reported_reviews_and_dismiss_reports()
    {
        using var factory = new TestApiFactory();
        Review review = factory.AddReview(Guid.NewGuid(), "تقييم");
        factory.Reviews.Reports.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Abusive, null, DateTimeOffset.UtcNow));
        HttpClient member = factory.ClientFor(MemberId);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/moderation/reviews/reported")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.GetAsync("/api/moderation/reviews/reported")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PostAsync($"/api/moderation/reviews/{review.Id}/dismiss-reports", null)).StatusCode);
        Assert.Single(factory.Reviews.Reports);
    }

    [Fact]
    public async Task Moderators_see_reported_reviews_with_their_reports()
    {
        using var factory = new TestApiFactory();
        Guid agencyId = Guid.NewGuid();
        Review review = factory.AddReview(agencyId, "مكتب نصاب");
        factory.AddReview(Guid.NewGuid(), "لم يُبلَّغ عنه");
        DateTimeOffset reportedAt = new(2026, 12, 24, 8, 0, 0, TimeSpan.Zero);
        factory.Reviews.Reports.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Fake, "ليس عميلاً", reportedAt));
        factory.Reviews.Reports.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Abusive, null, reportedAt.AddMinutes(5)));

        HttpResponseMessage response = await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/reviews/reported");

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
        Assert.Equal("مكتب نصاب", item.GetProperty("comment").GetString());
        Assert.Equal(2, item.GetProperty("reportCount").GetInt32());
        Assert.Equal(MemberId, item.GetProperty("authorUserId").GetGuid());
        Assert.False(item.GetProperty("authorIsStopped").GetBoolean());
        JsonElement[] reports = [.. item.GetProperty("reports").EnumerateArray()];
        Assert.Equal(["Abusive", "Fake"], reports.Select(report => report.GetProperty("reason").GetString()));
        Assert.Equal("ليس عميلاً", reports[1].GetProperty("comment").GetString());
        Assert.Equal(reportedAt, reports[1].GetProperty("createdAt").GetDateTimeOffset());

        Assert.Equal(HttpStatusCode.BadRequest, (await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/reviews/reported?page=0")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await factory.ClientFor(ModeratorId).GetAsync("/api/moderation/reviews/reported?page=x")).StatusCode);
    }

    [Fact]
    public async Task Dismissing_keeps_the_review_deletes_its_reports_and_logs_it()
    {
        using var factory = new TestApiFactory();
        Review review = factory.AddReview(Guid.NewGuid(), "تقييم صادق");
        factory.Reviews.Reports.Add(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Fake, null, DateTimeOffset.UtcNow));
        HttpClient moderator = factory.ClientFor(ModeratorId);

        Assert.Equal(HttpStatusCode.NotFound, (await moderator.PostAsync($"/api/moderation/reviews/{Guid.NewGuid()}/dismiss-reports", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await moderator.PostAsync("/api/moderation/reviews/not-a-guid/dismiss-reports", null)).StatusCode);

        HttpResponseMessage dismissed = await moderator.PostAsync($"/api/moderation/reviews/{review.Id}/dismiss-reports", null);

        Assert.Equal(HttpStatusCode.NoContent, dismissed.StatusCode);
        Assert.Single(factory.Reviews.Items);
        Assert.Empty(factory.Reviews.Reports);
        ModerationLogEntry entry = Assert.Single(factory.Log.Entries);
        Assert.Equal((ModerationLogAction.ReviewReportsDismissed, review.Id, ModeratorId), (entry.Action, entry.SubjectId, entry.ModeratorUserId));
        Assert.StartsWith("reports=1; ", entry.Details, StringComparison.Ordinal);

        // A second dismissal finds nothing to dismiss.
        Assert.Equal(HttpStatusCode.Conflict, (await moderator.PostAsync($"/api/moderation/reviews/{review.Id}/dismiss-reports", null)).StatusCode);
        Assert.Single(factory.Log.Entries);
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
                    ["Moderation:ModeratorEmails:0"] = ModeratorEmail,
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IReviewRepository>();
            services.AddSingleton<IReviewRepository>(Reviews);
            services.RemoveAll<IReviewModerationQuery>();
            services.AddSingleton<IReviewModerationQuery>(Reviews);
            services.RemoveAll<IReviewReportRepository>();
            services.AddSingleton<IReviewReportRepository>(Reviews);
            services.RemoveAll<IModerationLog>();
            services.AddSingleton<IModerationLog>(Log);
            services.RemoveAll<IAccountEmailLookup>();
            services.AddSingleton<IAccountEmailLookup>(new Emails());
        }
    }

    private sealed class Emails : IAccountEmailLookup
    {
        public Task<EmailAddress?> FindEmailAsync(Guid userId, CancellationToken cancellationToken = default) =>
            Task.FromResult<EmailAddress?>(userId == ModeratorId ? EmailAddress.Create(ModeratorEmail) : null);
    }

    private sealed class InMemoryReviews : IReviewRepository, IReviewModerationQuery, IReviewReportRepository
    {
        private readonly Lock _gate = new();

        public List<Review> Items { get; } = [];

        public List<ReviewReport> Reports { get; } = [];

        Task IReviewReportRepository.AddAsync(ReviewReport report, CancellationToken cancellationToken)
        {
            lock (_gate)
                Reports.Add(report);
            return Task.CompletedTask;
        }

        public Task<int> CountRecentAsync(Guid reviewId, DateTimeOffset since, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(Reports.Count(report => report.ReviewId == reviewId && report.CreatedAt >= since));
        }

        public Task<int> DeleteByReviewAsync(Guid reviewId, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                return Task.FromResult(Reports.RemoveAll(report => report.ReviewId == reviewId));
        }

        public Task<ReportedReviewPage> ListReportedAsync(int skip, int take, CancellationToken cancellationToken = default)
        {
            lock (_gate)
            {
                List<ReportedReview> reported =
                [
                    .. Reports
                        .GroupBy(report => report.ReviewId)
                        .OrderBy(group => group.Min(report => report.CreatedAt))
                        .Select(group => (Review: Items.Find(review => review.Id == group.Key), Reports: group.ToList()))
                        .Where(row => row.Review is not null)
                        .Select(row => new ReportedReview(
                            new ReviewForModeration(row.Review!, "مكتب الاختبار"),
                            row.Reports.Count,
                            [.. row.Reports.OrderByDescending(report => report.CreatedAt).Take(ReportedReview.MaximumReportsShown)])),
                ];
                return Task.FromResult(new ReportedReviewPage([.. reported.Skip(skip).Take(take)], reported.Count > skip + take));
            }
        }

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

        public Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Count(review => review.AuthorUserId == authorUserId && review.CreatedAt > since));

        public Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                Items.Add(review);
            return Task.FromResult(true);
        }

        public Task<bool> TryDeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            lock (_gate)
                Items.RemoveAll(review => review.Id == id);
            return Task.FromResult(true);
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
