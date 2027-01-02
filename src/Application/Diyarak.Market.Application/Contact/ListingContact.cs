using Diyarak.Market.Listing;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

/// <summary>The address a user signs in with, without Market depending on Identity.</summary>
public interface IAccountEmailLookup
{
    public Task<EmailAddress?> FindEmailAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>The number that visitors contact a user at. The user typed it, and nobody checked it (ADR-0290).</summary>
public interface IContactPhoneLookup
{
    public Task<PhoneNumber?> FindContactPhoneAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}

public interface IContactPhoneRepository : IContactPhoneLookup
{
    public Task SetAsync(Guid userId, PhoneNumber phoneNumber, CancellationToken cancellationToken = default);
}

public sealed class SetContactPhoneUseCase(IContactPhoneRepository phones)
{
    public static Error InvalidPhoneNumber { get; } =
        Error.Validation(
            "market.contact_phone.invalid",
            "The phone number must use international E.164 format, for example +963912345678.");

    public async Task<Result> ExecuteAsync(Guid userId, string? phoneNumber, CancellationToken cancellationToken = default)
    {
        if (!PhoneNumber.TryCreate(phoneNumber, out PhoneNumber? phone))
            return Result.Failure(InvalidPhoneNumber);

        await phones.SetAsync(userId, phone, cancellationToken);
        return Result.Success();
    }
}

public sealed record ListingContactDetails(
    PhoneNumber PhoneNumber,
    bool AllowCalls,
    bool AllowWhatsApp);

public static class GetListingContactErrors
{
    public static Error NotFound { get; } =
        Error.NotFound(
            "market.listing_contact.not_found",
            "No contact details are available for this Listing.");
}

/// <summary>Reveals contact details for a Published Listing whose publisher opted in.</summary>
public sealed class GetListingContactUseCase(
    IMarketListingRepository listings,
    IContactPhoneLookup phones,
    Statistics.IListingStatisticsStore? statistics = null,
    TimeProvider? timeProvider = null)
{
    public async Task<Result<ListingContactDetails>> ExecuteAsync(
        Guid listingId,
        Guid? visitorUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (listingId == Guid.Empty)
            return Result.Failure<ListingContactDetails>(GetListingContactErrors.NotFound);

        MarketListing? listing = await listings.FindByIdAsync(listingId, cancellationToken);

        if (listing is not { Status: ListingStatus.Published, Contact: { } contact })
            return Result.Failure<ListingContactDetails>(GetListingContactErrors.NotFound);

        PhoneNumber? phone = await phones.FindContactPhoneAsync(listing.PublisherUserId, cancellationToken);

        if (phone is null)
            return Result.Failure<ListingContactDetails>(GetListingContactErrors.NotFound);

        // Publishers who try their own button are not counted (ADR-0330), as with views.
        if (statistics is not null && listing.PublisherUserId != visitorUserId)
        {
            DateOnly today = Statistics.StatisticsCalendar.Today((timeProvider ?? TimeProvider.System).GetUtcNow());
            await statistics.IncrementAsync(listing.Id, today, Statistics.ListingStatistic.ContactReveal, cancellationToken);
        }

        return Result.Success(new ListingContactDetails(phone, contact.AllowCalls, contact.AllowWhatsApp));
    }
}
