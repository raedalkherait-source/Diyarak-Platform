using Diyarak.Platform.BuildingBlocks;

namespace Diyarak.Market.Application;

public sealed class ListOwnedListingsUseCase
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaximumPageSize = 100;
    public const int MaximumTextLength = 100;

    private readonly IMarketListingRepository _listingRepository;

    public ListOwnedListingsUseCase(
        IMarketListingRepository listingRepository)
    {
        ArgumentNullException.ThrowIfNull(listingRepository);
        _listingRepository = listingRepository;
    }

    public async Task<Result<OwnedListingPage>> ExecuteAsync(
        Guid actorUserId,
        int page,
        int pageSize,
        OwnedListingFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (actorUserId == Guid.Empty)
        {
            return Result.Failure<OwnedListingPage>(
                ListOwnedListingsErrors.InvalidActorIdentifier);
        }

        if (page <= 0 ||
            pageSize <= 0 ||
            pageSize > MaximumPageSize)
        {
            return Result.Failure<OwnedListingPage>(
                ListOwnedListingsErrors.InvalidPagination);
        }

        filter ??= new OwnedListingFilter();
        if (filter.Text?.Length > MaximumTextLength)
        {
            return Result.Failure<OwnedListingPage>(
                ListOwnedListingsErrors.InvalidFilter);
        }

        long skip = ((long)page - 1) * pageSize;
        if (skip > int.MaxValue)
        {
            return Result.Failure<OwnedListingPage>(
                ListOwnedListingsErrors.InvalidPagination);
        }

        OwnedListingSlice slice =
            await _listingRepository.FindPageByPublisherUserIdAsync(
                actorUserId,
                filter,
                (int)skip,
                pageSize,
                cancellationToken);

        if (slice.Items.Any(
                listing =>
                    listing.PublisherUserId != actorUserId))
        {
            throw new InvalidOperationException(
                "The owned Listing query returned a Listing for another publisher.");
        }

        return Result.Success(
            new OwnedListingPage(
                slice.Items,
                page,
                pageSize,
                skip + slice.Items.Count < slice.Total,
                slice.Total,
                slice.StatusCounts,
                slice.FoundCounts,
                slice.AwaitingConfirmation));
    }
}
