using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Company;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>The public directory of contractors (ADR-0216).</summary>
[Collection(DatabaseTests.Name)]
public sealed class ContractorDirectoryTests(PostgreSqlDatabase database)
{
    [PostgreSqlFact]
    public async Task The_best_rated_come_first_and_one_review_does_not_make_the_best()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IContractorDirectoryQuery directory = services.GetRequiredService<IContractorDirectoryQuery>();
        // Other tests share the database, so these are found by a word of their own.
        string mark = Guid.NewGuid().ToString("N");
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Contractor bad = await AddAsync("سيئ", 6, [1, 2]);
        Contractor once = await AddAsync("مرة", 5, [5]);
        Contractor older = await AddAsync("ورشة الأمانة", 1, []);
        Contractor known = await AddAsync("معروف", 2, [5, 4, 5, 5, 4, 5]);
        Contractor newer = await AddAsync("بلاط 100%", 3, [], ContractorSpecialty.Tiling, "المزة");
        await AddAsync("مسودة", 4, [5, 5], published: false);

        ContractorDirectoryPage all = await directory.ListAsync(null, null, [mark], 0, 10);
        Assert.Equal([known.Id, once.Id, newer.Id, older.Id, bad.Id], all.Items.Select(item => item.Contractor.Id));
        Assert.Equal((28d / 6, 6), (all.Items[0].AverageRating!.Value, all.Items[0].ReviewCount));
        Assert.Equal((null, 0), (all.Items[2].AverageRating, all.Items[2].ReviewCount));
        Assert.False(all.HasMore);

        ContractorDirectoryPage second = await directory.ListAsync(null, null, [mark], 1, 1);
        Assert.Equal(once.Id, Assert.Single(second.Items).Contractor.Id);
        Assert.True(second.HasMore);

        // The district and the text count too, spellings do not matter, and a sign that has a meaning in SQL is an ordinary one.
        Assert.Equal(newer.Id, await OneAsync("المزه"));
        Assert.Equal(newer.Id, await OneAsync("100%"));
        Assert.Equal(older.Id, await OneAsync("الامانه"));
        Assert.Empty((await directory.ListAsync(null, null, [mark, "1%0"], 0, 10)).Items);
        Assert.Equal(newer.Id, Assert.Single((await directory.ListAsync("Aleppo", ContractorSpecialty.Tiling, [mark], 0, 10)).Items).Contractor.Id);
        Assert.Empty((await directory.ListAsync("Homs", null, [mark], 0, 10)).Items);

        async Task<Guid> OneAsync(string word) =>
            Assert.Single((await directory.ListAsync(null, null, [mark, word], 0, 10)).Items).Contractor.Id;

        async Task<Contractor> AddAsync(string name, int minute, int[] ratings, ContractorSpecialty specialty = ContractorSpecialty.Painting, string? district = null, bool published = true)
        {
            var contractor = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), name, $"نص {mark}", "Aleppo", district, specialty, "+963912345678", now.AddMinutes(minute));
            if (published)
                contractor.Publish();
            Assert.True(await services.GetRequiredService<IContractorRepository>().TryAddAsync(contractor));
            foreach (int rating in ratings)
                Assert.True(await services.GetRequiredService<IReviewRepository>().TryAddAsync(Review.Create(Guid.NewGuid(), Guid.NewGuid(), contractor.Id, ReviewSubjectType.Contractor, rating, null, now)));
            return contractor;
        }
    }
}
