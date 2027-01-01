using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Company;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlContractorDirectoryQuery(PlatformDbContext db) : IContractorDirectoryQuery
{
    /// <summary>
    /// The order counts this many more reviews of middle rating for everyone. One review of five stars then does not
    /// come before forty that are nearly as good, and a contractor without reviews comes before a badly rated one.
    /// </summary>
    private const int AssumedReviews = 5;
    private const int AssumedRating = 3;

    public async Task<ContractorDirectoryPage> ListAsync(
        string? governorate,
        ContractorSpecialty? specialty,
        IReadOnlyCollection<string> words,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IQueryable<MarketContractorRecord> contractors = db.MarketContractors.AsNoTracking()
            .Where(contractor => contractor.IsPublished);

        if (governorate is not null)
            contractors = contractors.Where(contractor => contractor.Governorate == governorate);

        if (specialty is { } trade)
            contractors = contractors.Where(contractor => contractor.Specialty == (int)trade);

        foreach (string word in words)
        {
            string pattern = $"%{PostgreSqlPublishedListingQuery.EscapeLikePattern(PostgreSqlAgencyDirectoryQuery.Simple(word))}%";
            contractors = contractors.Where(contractor => EF.Functions.ILike(
                (contractor.Name + " " + (contractor.District ?? "") + " " + (contractor.Description ?? ""))
                    .Replace("أ", "ا").Replace("إ", "ا").Replace("آ", "ا").Replace("ة", "ه").Replace("ى", "ي"),
                pattern,
                @"\"));
        }

        // One extra row tells whether another page exists. The reviews of each contractor are looked up in their index:
        // joined to a grouped list of all reviews, PostgreSQL went through that list once for each contractor.
        IQueryable<MarketReviewRecord> reviews = db.ShownReviews();
        var rows = await contractors
            .Select(contractor => new
            {
                Contractor = contractor,
                Total = reviews.Where(review => review.SubjectId == contractor.Id).Sum(review => review.Rating),
                Count = reviews.Count(review => review.SubjectId == contractor.Id),
            })
            .OrderByDescending(row => (row.Total + (AssumedReviews * AssumedRating)) / (double)(row.Count + AssumedReviews))
            .ThenByDescending(row => row.Contractor.CreatedAt)
            .ThenBy(row => row.Contractor.Id)
            .Skip(skip)
            .Take(take + 1)
            .ToListAsync(cancellationToken);

        return new ContractorDirectoryPage(
            [.. rows.Take(take).Select(row => new ContractorWithRating(
                PostgreSqlContractorRepository.ToDomain(row.Contractor),
                row.Count == 0 ? null : (double)row.Total / row.Count,
                row.Count))],
            rows.Count > take);
    }
}
