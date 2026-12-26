using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Listing;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

public sealed class CreateListingUseCase
{
    private readonly IMarketListingRepository _listingRepository;
    private readonly IPropertyListingAuthorizationChecker
        _propertyListingAuthorizationChecker;
    private readonly IMarketTransactionRunner _transactionRunner;

    public CreateListingUseCase(
        IMarketListingRepository listingRepository,
        IPropertyListingAuthorizationChecker
            propertyListingAuthorizationChecker,
        IMarketTransactionRunner transactionRunner)
    {
        ArgumentNullException.ThrowIfNull(listingRepository);
        ArgumentNullException.ThrowIfNull(
            propertyListingAuthorizationChecker);
        ArgumentNullException.ThrowIfNull(transactionRunner);

        _listingRepository = listingRepository;
        _propertyListingAuthorizationChecker =
            propertyListingAuthorizationChecker;
        _transactionRunner = transactionRunner;
    }

    /// <summary>
    /// Creates a draft. A <paramref name="listingId"/> chosen by the sender makes sending again safe:
    /// the second time answers that the listing exists (ADR-0140).
    /// </summary>
    public async Task<Result<Guid>> ExecuteAsync(
        Guid propertyId,
        Guid actorUserId,
        Guid? listingId = null,
        CancellationToken cancellationToken = default)
    {
        if (propertyId == Guid.Empty)
        {
            return Result.Failure<Guid>(
                CreateListingErrors.InvalidPropertyIdentifier);
        }

        if (listingId == Guid.Empty)
        {
            return Result.Failure<Guid>(
                CreateListingErrors.InvalidListingIdentifier);
        }

        if (actorUserId == Guid.Empty)
        {
            return Result.Failure<Guid>(
                CreateListingErrors.InvalidActorIdentifier);
        }

        return await _transactionRunner.ExecuteAsync(
            async transactionalCancellationToken =>
            {
                bool canCreateListing =
                    await _propertyListingAuthorizationChecker
                        .CanCreateListingAsync(
                            propertyId,
                            actorUserId,
                            transactionalCancellationToken);

                if (!canCreateListing)
                {
                    return Result.Failure<Guid>(
                        CreateListingErrors.PropertyNotFound);
                }

                var listing = new MarketListing(
                    listingId ?? Guid.NewGuid(),
                    actorUserId,
                    new ListingSubjectReference(
                        propertyId,
                        MarketListingSubjectTypes.Property));

                if (listingId is null)
                    await _listingRepository.AddAsync(listing, transactionalCancellationToken);
                else if (!await _listingRepository.TryAddAsync(listing, transactionalCancellationToken))
                    return Result.Failure<Guid>(CreateListingErrors.IdentifierTaken);

                return Result.Success(listing.Id);
            },
            cancellationToken);
    }
}
