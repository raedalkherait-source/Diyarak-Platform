using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ReviewEndpointTests
{
    private static readonly Guid UserId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task List_reviews_returns_empty()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/reviews?subjectId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Get_rating_returns_zero_for_no_reviews()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync($"/api/market/public/reviews/rating?subjectId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(0, body.RootElement.GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task Create_review_unauthenticated_returns_401()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = Guid.NewGuid(), SubjectType = "Contractor", Rating = 4, Comment = "Good" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_review_for_non_existing_subject_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = Guid.NewGuid(), SubjectType = "Contractor", Rating = 4, Comment = "Good work" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_sixth_review_of_a_day_answers_429()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);
        for (int count = 0; count < CreateReviewUseCase.MaximumPerDay; count++)
            Assert.Equal(HttpStatusCode.Created, (await WriteAsync()).StatusCode);

        HttpResponseMessage refused = await WriteAsync();

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("market.review.too_many_today", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        Task<HttpResponseMessage> WriteAsync() => client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = factory.AddPublishedContractor(Guid.NewGuid()).Id, SubjectType = "Contractor", Rating = 1 });
    }

    [Fact]
    public async Task Create_review_with_invalid_subject_type_returns_400()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = Guid.NewGuid(), SubjectType = "Invalid", Rating = 4, Comment = "Test" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_review_for_contractor_returns_201()
    {
        using var factory = new TestApiFactory();
        Guid ownerId = Guid.NewGuid();
        Contractor contractor = factory.AddPublishedContractor(ownerId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 5, Comment = "Excellent" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument body = JsonDocument.Parse(json);
        Assert.Equal(5, body.RootElement.GetProperty("rating").GetInt32());
    }

    /// <summary>ADR-0255.</summary>
    [Fact]
    public async Task Somebody_signed_in_finds_their_own_review_and_nobody_learns_who_wrote_it()
    {
        using var factory = new TestApiFactory();
        Guid ownerId = Guid.NewGuid();
        Contractor contractor = factory.AddPublishedContractor(ownerId);
        string mine = $"/api/market/reviews/mine?subjectId={contractor.Id}";
        using HttpClient visitor = factory.CreateClient();
        using HttpClient author = factory.ClientFor(UserId);
        using HttpClient owner = factory.ClientFor(ownerId);

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync(mine)).StatusCode);
        Assert.Equal("""{"isOwner":false,"review":null}""", await author.GetStringAsync(mine));
        await author.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 2, Comment = "Late" });

        using JsonDocument own = JsonDocument.Parse(await author.GetStringAsync(mine));
        Assert.Equal("Late", own.RootElement.GetProperty("review").GetProperty("comment").GetString());
        Assert.Equal("""{"isOwner":true,"review":null}""", await owner.GetStringAsync(mine));

        string list = await visitor.GetStringAsync($"/api/market/public/reviews?subjectId={contractor.Id}");
        Assert.Contains("Late", list, StringComparison.Ordinal);
        Assert.DoesNotContain(UserId.ToString(), list, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>ADR-0256.</summary>
    [Fact]
    public async Task Only_the_owner_answers_a_review_and_can_take_the_answer_back()
    {
        using var factory = new TestApiFactory();
        Guid ownerId = Guid.NewGuid();
        Contractor contractor = factory.AddPublishedContractor(ownerId);
        using HttpClient visitor = factory.CreateClient();
        using HttpClient author = factory.ClientFor(UserId);
        using HttpClient owner = factory.ClientFor(ownerId);
        HttpResponseMessage created = await author.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 1, Comment = "Late" });
        using JsonDocument review = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        string reply = $"/api/market/reviews/{review.RootElement.GetProperty("id").GetGuid()}/reply";
        async Task<JsonElement> ShownAsync() => JsonDocument.Parse(
            await visitor.GetStringAsync($"/api/market/public/reviews?subjectId={contractor.Id}")).RootElement.GetProperty("items")[0].GetProperty("reply");

        Assert.Equal(JsonValueKind.Null, (await ShownAsync()).ValueKind);
        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.PutAsJsonAsync(reply, new { Text = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await author.PutAsJsonAsync(reply, new { Text = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(reply, new { Text = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await owner.PutAsJsonAsync(reply, new { Text = new string('x', 1001) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await owner.PutAsJsonAsync($"/api/market/reviews/{Guid.NewGuid()}/reply", new { Text = "x" })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await owner.PutAsJsonAsync(reply, new { Text = " The road was closed " })).StatusCode);
        Assert.Equal("The road was closed", (await ShownAsync()).GetProperty("text").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await author.DeleteAsync(reply)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(reply)).StatusCode);
        Assert.Equal(JsonValueKind.Null, (await ShownAsync()).ValueKind);
    }

    /// <summary>ADR-0257. Which reviews are news is tested on PostgreSQL.</summary>
    [Fact]
    public async Task News_about_reviews_are_for_people_who_are_signed_in()
    {
        using var factory = new TestApiFactory();
        using HttpClient visitor = factory.CreateClient();
        using HttpClient client = factory.ClientFor(UserId);

        Assert.Equal(HttpStatusCode.Unauthorized, (await visitor.GetAsync("/api/market/reviews/news")).StatusCode);
        Assert.Equal("""{"received":[],"answers":[]}""", await client.GetStringAsync("/api/market/reviews/news"));
    }

    [Fact]
    public async Task Create_duplicate_review_returns_409()
    {
        using var factory = new TestApiFactory();
        Guid ownerId = Guid.NewGuid();
        Contractor contractor = factory.AddPublishedContractor(ownerId);
        using HttpClient client = factory.ClientFor(UserId);

        await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 5, Comment = "First" });
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 3, Comment = "Second" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_review_returns_204()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.AddPublishedContractor(Guid.NewGuid());
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage createResponse = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 4, Comment = "Delete me" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Guid reviewId = created.RootElement.GetProperty("id").GetGuid();

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/reviews/{reviewId}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Delete_non_existing_review_returns_404()
    {
        using var factory = new TestApiFactory();
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.DeleteAsync($"/api/market/reviews/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Cannot_review_own_contractor_profile()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.AddPublishedContractor(UserId);
        using HttpClient client = factory.ClientFor(UserId);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 5, Comment = "Self review" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_review_of_another_author_returns_404_and_keeps_it()
    {
        using var factory = new TestApiFactory();
        Contractor contractor = factory.AddPublishedContractor(Guid.NewGuid());
        using HttpClient author = factory.ClientFor(UserId);
        using HttpClient stranger = factory.ClientFor(Guid.NewGuid());

        HttpResponseMessage createResponse = await author.PostAsJsonAsync("/api/market/reviews",
            new { SubjectId = contractor.Id, SubjectType = "Contractor", Rating = 4, Comment = "Mine" });
        using JsonDocument created = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        Guid reviewId = created.RootElement.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"/api/market/reviews/{reviewId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await author.DeleteAsync($"/api/market/reviews/{reviewId}")).StatusCode);
    }

    private sealed class TestApiFactory : TestApiFactoryBase
    {
        private readonly InMemoryContractorRepository _contractors = new();
        private readonly InMemoryReviewRepository _reviews = new();

        public Contractor AddPublishedContractor(Guid ownerUserId)
        {
            var contractor = Contractor.Create(
                Guid.NewGuid(), ownerUserId, "Test Contractor", null,
                "Damascus", null, ContractorSpecialty.GeneralConstruction,
                "+963912345678", DateTimeOffset.UtcNow);
            contractor.Publish();
            _contractors.Items[contractor.Id] = contractor;
            return contractor;
        }

        protected override void ConfigureTestServices(IServiceCollection services)
        {
            services.RemoveAll<IContractorRepository>();
            services.AddSingleton<IContractorRepository>(_contractors);
            services.RemoveAll<IReviewRepository>();
            services.AddSingleton<IReviewRepository>(_reviews);
        }
    }

    private sealed class InMemoryContractorRepository : IContractorRepository
    {
        public Dictionary<Guid, Contractor> Items { get; } = [];

        public Task<Contractor?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.GetValueOrDefault(id));

        public Task<Contractor?> FindByOwnerAsync(Guid ownerUserId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Items.Values.FirstOrDefault(c => c.OwnerUserId == ownerUserId));

        public Task<bool> TryAddAsync(Contractor contractor, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.FromResult(true);
        }

        public Task<bool> TrySaveAsync(Contractor contractor, long expectedVersion, CancellationToken cancellationToken = default)
        {
            Items[contractor.Id] = contractor;
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<string>?> TryDeleteAsync(Guid id, long expectedVersion, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>?>(Items.Remove(id) ? [] : null);
    }

    private sealed class InMemoryReviewRepository : IReviewRepository
    {
        private readonly List<Review> _reviews = [];

        public Task<Review?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_reviews.FirstOrDefault(r => r.Id == id));

        public Task<Review?> FindByAuthorAndSubjectAsync(Guid authorUserId, Guid subjectId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_reviews.FirstOrDefault(r => r.AuthorUserId == authorUserId && r.SubjectId == subjectId));

        public Task<IReadOnlyList<Review>> ListBySubjectAsync(Guid subjectId, int offset, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Review>>([.. _reviews.Where(r => r.SubjectId == subjectId).Skip(offset).Take(take)]);

        public Task<(double Average, int Count)?> GetSubjectAverageAsync(Guid subjectId, CancellationToken cancellationToken = default)
        {
            var subjectReviews = _reviews.Where(r => r.SubjectId == subjectId).ToArray();
            if (subjectReviews.Length == 0)
                return Task.FromResult<(double, int)?>(null);
            return Task.FromResult<(double, int)?>((subjectReviews.Average(r => r.Rating), subjectReviews.Length));
        }

        public Task<bool> TrySaveReplyAsync(Review review, CancellationToken cancellationToken = default) => Task.FromResult(true);

        public Task<int> HoldAndCountByAuthorAsync(Guid authorUserId, DateTimeOffset since, CancellationToken cancellationToken = default) =>
            Task.FromResult(_reviews.Count(review => review.AuthorUserId == authorUserId && review.CreatedAt > since));

        public Task<bool> TryAddAsync(Review review, CancellationToken cancellationToken = default)
        {
            _reviews.Add(review);
            return Task.FromResult(true);
        }

        public Task<bool> TryDeleteAsync(Guid id, CancellationToken cancellationToken = default)
        {
            _reviews.RemoveAll(r => r.Id == id);
            return Task.FromResult(true);
        }
    }
}
