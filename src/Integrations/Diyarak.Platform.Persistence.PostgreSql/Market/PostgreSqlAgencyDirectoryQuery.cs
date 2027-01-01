using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlAgencyDirectoryQuery(PlatformDbContext db) : IAgencyDirectoryQuery
{
    public async Task<AgencyDirectoryPage> ListAsync(
        string? governorate,
        IReadOnlyCollection<string> words,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(words);
        ArgumentOutOfRangeException.ThrowIfNegative(skip);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(take);

        IQueryable<MarketAgencyRecord> agencies = db.MarketAgencies.AsNoTracking()
            .Where(agency => agency.SuspensionReason == null && agency.ReviewRequestedAt == null);

        if (governorate is not null)
            agencies = agencies.Where(agency => agency.Governorate == governorate);

        foreach (string word in words)
        {
            // The letters that people often mix up are made equal on both sides.
            string pattern = $"%{PostgreSqlPublishedListingQuery.EscapeLikePattern(Simple(word))}%";
            agencies = agencies.Where(agency => EF.Functions.ILike(
                (agency.Name + " " + agency.City)
                    .Replace("أ", "ا").Replace("إ", "ا").Replace("آ", "ا").Replace("ة", "ه").Replace("ى", "ي"),
                pattern,
                @"\"));
        }

        // One extra row tells whether another page exists.
        IQueryable<MarketReviewRecord> reviews = db.ShownReviews();
        var rows = await agencies
            .Select(agency => new
            {
                Agency = agency,
                Verified = agency.VerificationStatus == (int)AgencyVerificationStatus.Verified,
                Published = db.MarketListings.Count(listing =>
                    listing.PublisherUserId == agency.OwnerUserId && listing.Status == (int)ListingStatus.Published),
            })
            .Where(row => row.Verified || row.Published > 0)
            .OrderByDescending(row => row.Verified)
            .ThenByDescending(row => row.Published)
            .ThenBy(row => row.Agency.Name)
            .ThenBy(row => row.Agency.Id)
            .Skip(skip)
            .Take(take + 1)
            .Select(row => new
            {
                row.Agency,
                row.Published,
                Average = reviews.Where(review => review.SubjectId == row.Agency.Id).Average(review => (double?)review.Rating),
                Reviews = reviews.Count(review => review.SubjectId == row.Agency.Id),
            })
            .ToListAsync(cancellationToken);

        return new AgencyDirectoryPage(
            [.. rows.Take(take).Select(row => new AgencyInDirectory(
                PostgreSqlAgencyRepository.ToDomain(row.Agency), row.Published, row.Average, row.Reviews))],
            rows.Count > take);
    }

    /// <summary>Letters that people often mix up, made equal.</summary>
    internal static string Simple(string word) =>
        word.Replace('أ', 'ا').Replace('إ', 'ا').Replace('آ', 'ا').Replace('ة', 'ه').Replace('ى', 'ي');
}
