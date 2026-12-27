using Diyarak.Market.Company;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Agencies;

/// <summary>An agency in the public directory, with its published listings and its rating, if anybody rated it.</summary>
public sealed record AgencyInDirectory(Agency Agency, int PublishedListings, double? AverageRating, int ReviewCount);

public sealed record AgencyDirectoryPage(IReadOnlyList<AgencyInDirectory> Items, bool HasMore);

public interface IAgencyDirectoryQuery
{
    /// <summary>
    /// Agencies that visitors can find (ADR-0200): verified ones, and others with a published listing, never
    /// suspended ones. Verified ones come first, then those with most published listings. Each of the
    /// <paramref name="words"/> must be in the name or the city, in any common spelling.
    /// </summary>
    public Task<AgencyDirectoryPage> ListAsync(
        string? governorate,
        IReadOnlyCollection<string> words,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}

/// <summary>The public directory of agencies.</summary>
public sealed class ListPublicAgenciesUseCase(IAgencyDirectoryQuery query)
{
    public const int PageSize = 20;
    public const int MaximumPage = 500;
    public const int MaximumSearchLength = 100;
    private const int MaximumWords = 6;

    public async Task<Result<AgencyDirectoryPage>> ExecuteAsync(
        string? governorate,
        string? search,
        int page,
        CancellationToken cancellationToken = default)
    {
        string? place = string.IsNullOrWhiteSpace(governorate) ? null : governorate.Trim();
        if (page is < 1 or > MaximumPage ||
            search?.Length > MaximumSearchLength ||
            (place is not null && !KnownGovernorate.Includes(place)))
        {
            return Result.Failure<AgencyDirectoryPage>(AgencyErrors.InvalidRequest);
        }

        string[] words = [.. (search ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(MaximumWords)];
        return Result.Success(await query.ListAsync(place, words, (page - 1) * PageSize, PageSize, cancellationToken));
    }
}
