using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>What the bell tells about reviews (ADR-0257).</summary>
[Collection(DatabaseTests.Name)]
public sealed class ReviewNewsTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task Owners_learn_of_unanswered_reviews_and_authors_of_answers_while_the_page_is_public()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IReviewNewsQuery query = services.GetRequiredService<IReviewNewsQuery>();
        IReviewRepository reviews = services.GetRequiredService<IReviewRepository>();
        Guid owner = Guid.NewGuid(), author = Guid.NewGuid();
        DateTimeOffset now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
        DateTimeOffset since = now.AddDays(-30);

        var contractor = Contractor.Create(Guid.NewGuid(), owner, "دهان", null, "Aleppo", null, ContractorSpecialty.Painting, "+963912345678", now);
        contractor.Publish();
        Assert.True(await services.GetRequiredService<IContractorRepository>().TryAddAsync(contractor));
        Agency agency = Agency.Create(Guid.NewGuid(), owner, $"مكتب {owner:N}", null, "Aleppo", "حلب");
        Assert.True(await services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency));

        Review ofAgency = await AddAsync(author, agency.Id, ReviewSubjectType.Agency, 2, now.AddDays(-1));
        Review ofContractor = await AddAsync(author, contractor.Id, ReviewSubjectType.Contractor, 5, now.AddDays(-2));
        await AddAsync(Guid.NewGuid(), contractor.Id, ReviewSubjectType.Contractor, 1, now.AddDays(-31));

        ReviewNews news = await query.ListAsync(owner, since, 10);
        Assert.Equal([(ofAgency.Id, agency.Name, 2), (ofContractor.Id, "دهان", 5)], news.Received.Select(item => (item.ReviewId, item.SubjectName, item.Rating)));
        Assert.Empty(news.Answers);
        Assert.Single((await query.ListAsync(owner, since, 1)).Received);

        // An answer ends the news for the owner, and is news for the author.
        ofContractor.SetReply("شكراً", now);
        Assert.True(await reviews.TrySaveReplyAsync(ofContractor));
        Assert.Equal(ofAgency.Id, Assert.Single((await query.ListAsync(owner, since, 10)).Received).ReviewId);
        ReviewNews forAuthor = await query.ListAsync(author, since, 10);
        Assert.Empty(forAuthor.Received);
        ReviewNewsItem answer = Assert.Single(forAuthor.Answers);
        Assert.Equal((ofContractor.Id, contractor.Id, ReviewSubjectType.Contractor, now), (answer.ReviewId, answer.SubjectId, answer.SubjectType, answer.At));

        // Nobody is led to a page that is not there.
        long version = agency.Version;
        agency.Suspend("سبب");
        Assert.True(await services.GetRequiredService<IAgencyRepository>().TrySaveAsync(agency, version));
        Assert.Empty((await query.ListAsync(owner, since, 10)).Received);

        async Task<Review> AddAsync(Guid by, Guid subject, ReviewSubjectType type, int rating, DateTimeOffset at)
        {
            Review review = Review.Create(Guid.NewGuid(), by, subject, type, rating, null, at);
            Assert.True(await reviews.TryAddAsync(review));
            return review;
        }
    }
}
