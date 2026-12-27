using Diyarak.Market.Application.Photos;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application.Contractors;

public sealed record ContractorWithRating(Contractor Contractor, double? AverageRating, int ReviewCount);

public sealed record ContractorDirectoryPage(IReadOnlyList<ContractorWithRating> Items, bool HasMore);

public interface IContractorDirectoryQuery
{
    /// <summary>
    /// Published contractors, the best rated first (ADR-0216). Each of the <paramref name="words"/> must be in the name,
    /// the description or the district, in any common spelling.
    /// </summary>
    public Task<ContractorDirectoryPage> ListAsync(
        string? governorate,
        ContractorSpecialty? specialty,
        IReadOnlyCollection<string> words,
        int skip,
        int take,
        CancellationToken cancellationToken = default);
}

public sealed record ContractorInDirectory(Contractor Contractor, double? AverageRating, int ReviewCount, IReadOnlyList<ListingPhoto> Photos);

public sealed record PublicContractorPage(IReadOnlyList<ContractorInDirectory> Items, bool HasMore);

/// <summary>The public directory of contractors.</summary>
public sealed class ListPublicContractorsUseCase(IContractorDirectoryQuery query, IContractorPhotoRepository photos)
{
    public const int PageSize = 20;
    public const int MaximumSearchLength = 100;
    private const int LastPage = 1000;
    private const int MaximumWords = 6;

    public async Task<Result<PublicContractorPage>> ExecuteAsync(
        int page,
        string? governorate,
        ContractorSpecialty? specialty,
        string? search,
        CancellationToken cancellationToken = default)
    {
        if (search?.Length > MaximumSearchLength)
            return Result.Failure<PublicContractorPage>(ContractorErrors.InvalidRequest);

        string[] words = [.. (search ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Take(MaximumWords)];
        ContractorDirectoryPage found = await query.ListAsync(
            governorate, specialty, words, (Math.Clamp(page, 1, LastPage) - 1) * PageSize, PageSize, cancellationToken);
        IReadOnlyDictionary<Guid, IReadOnlyList<ListingPhoto>> photoMap =
            await photos.ListByListingsAsync([.. found.Items.Select(item => item.Contractor.Id)], cancellationToken);

        return Result.Success(new PublicContractorPage(
            [.. found.Items.Select(item => new ContractorInDirectory(
                item.Contractor, item.AverageRating, item.ReviewCount, photoMap.GetValueOrDefault(item.Contractor.Id, [])))],
            found.HasMore));
    }
}
