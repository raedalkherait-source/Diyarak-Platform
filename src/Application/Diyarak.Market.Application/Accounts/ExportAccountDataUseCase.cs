using Diyarak.Market.Application.Payments;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.BuildingBlocks;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Market.Application.Accounts;

/// <summary>
/// Everything the platform stores about one user, as the user is entitled to read it. Secrets
/// (token and code hashes), moderator identities and other users' data are left out; listing
/// reports are left out because they belong to the reporters, who are not recorded.
/// </summary>
/// <param name="GeneratedAt">When the export was taken.</param>
/// <param name="UserId">The platform's identifier for the user.</param>
/// <param name="EmailAccounts">The email addresses the user signs in with.</param>
/// <param name="ContactPhone">The number shown to visitors who want to contact the user, if any.</param>
/// <param name="Sessions">Sign-in sessions, without their token hashes.</param>
/// <param name="Properties">Properties the user owns.</param>
/// <param name="Listings">Listings the user published or drafted, with photos and statistics.</param>
/// <param name="Favorites">Listings the user saved.</param>
/// <param name="SavedSearches">The user's saved searches.</param>
/// <param name="Reviews">Reviews the user wrote.</param>
/// <param name="ReviewReplies">What the user answered to reviews of their contractor profile or agency.</param>
/// <param name="Contractors">Contractor profiles the user owns.</param>
/// <param name="Agency">The agency the user owns, if any.</param>
/// <param name="PaymentOrders">Payment orders the user placed.</param>
/// <param name="PublishingStop">Set while moderators let the account publish nothing (ADR-0310).</param>
/// <param name="ClearedNumbers">Numbers that a stopped account had too (ADR-0311).</param>
/// <param name="ReviewEmailsStopped">Whether the user turned emails about new reviews off (ADR-0326).</param>
public sealed record AccountDataExport(
    DateTimeOffset GeneratedAt,
    Guid UserId,
    IReadOnlyList<ExportedEmailAccount> EmailAccounts,
    string? ContactPhone,
    IReadOnlyList<ExportedSession> Sessions,
    IReadOnlyList<ExportedProperty> Properties,
    IReadOnlyList<ExportedListing> Listings,
    IReadOnlyList<ExportedFavorite> Favorites,
    IReadOnlyList<ExportedSavedSearch> SavedSearches,
    IReadOnlyList<ExportedReview> Reviews,
    IReadOnlyList<ExportedReviewReply> ReviewReplies,
    IReadOnlyList<ExportedContractor> Contractors,
    ExportedAgency? Agency,
    IReadOnlyList<ExportedPaymentOrder> PaymentOrders,
    ExportedPublishingStop? PublishingStop = null,
    IReadOnlyList<ExportedClearedNumber>? ClearedNumbers = null,
    bool ReviewEmailsStopped = false);

/// <param name="StoppedAt">Since when.</param>
/// <param name="Reason">What the moderators gave as the reason.</param>
/// <param name="NumberKeys">The last nine digits of the numbers that the account had then (ADR-0311).</param>
/// <param name="PhotoFingerprints">How the photos of its listings, work and projects looked then (ADR-0313, ADR-0327, ADR-0328).</param>
public sealed record ExportedPublishingStop(
    DateTimeOffset StoppedAt,
    string Reason,
    IReadOnlyList<string> NumberKeys,
    IReadOnlyList<long> PhotoFingerprints);

/// <param name="NumberKey">The last nine digits of a number that a stopped account had too.</param>
/// <param name="ClearedAt">When moderators said that the two are not the same person (ADR-0311).</param>
public sealed record ExportedClearedNumber(string NumberKey, DateTimeOffset ClearedAt);

/// <param name="Email">The verified address.</param>
/// <param name="CreatedAt">When the address was first verified.</param>
public sealed record ExportedEmailAccount(
    string Email,
    DateTimeOffset CreatedAt);

/// <param name="CreatedAt">When the user signed in.</param>
/// <param name="LastRotatedAt">When the session last refreshed its token.</param>
/// <param name="ExpiresAt">When the session stops being usable.</param>
/// <param name="RevokedAt">When the session was signed out, if it was.</param>
/// <param name="Browser">Browser family it was signed in from, e.g. Chrome (ADR-0098); null when unknown.</param>
/// <param name="Platform">Operating system it was signed in from, e.g. Android; null when unknown.</param>
public sealed record ExportedSession(
    DateTimeOffset CreatedAt,
    DateTimeOffset LastRotatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? RevokedAt,
    string? Browser = null,
    string? Platform = null);

/// <param name="Value">The measured area.</param>
/// <param name="Unit">The unit of <paramref name="Value"/>.</param>
public sealed record ExportedArea(
    decimal Value,
    AreaUnit Unit);

/// <summary>A property as stored, including its exact location, which only the owner sees.</summary>
/// <param name="Id">The property's identifier.</param>
/// <param name="Category">Residential, commercial, land and so on.</param>
/// <param name="Governorate">The governorate.</param>
/// <param name="City">The city.</param>
/// <param name="District">The district.</param>
/// <param name="Street">The street.</param>
/// <param name="HouseNumber">The house number.</param>
/// <param name="PostalCode">The postal code.</param>
/// <param name="Latitude">The exact latitude of the map pin.</param>
/// <param name="Longitude">The exact longitude of the map pin.</param>
/// <param name="LivingArea">The living area.</param>
/// <param name="UsableArea">The usable area.</param>
/// <param name="TotalRooms">The number of rooms.</param>
/// <param name="BedroomCount">The number of bedrooms.</param>
/// <param name="BathroomCount">The number of bathrooms.</param>
/// <param name="FurnishingQuality">The furnishing.</param>
/// <param name="Features">The listed features.</param>
/// <param name="ConstructionYear">The construction year.</param>
/// <param name="LastModernizationYear">The year of the last modernisation.</param>
/// <param name="CommercialSubtype">The kind of commercial property.</param>
/// <param name="SalesArea">The sales area of a commercial property.</param>
/// <param name="TotalArea">The total area.</param>
/// <param name="ParkingSpaceCount">The number of parking spaces.</param>
/// <param name="LegalTitleType">The kind of title deed.</param>
/// <param name="FinishingLevel">The finishing level.</param>
/// <param name="FloorNumber">The floor the property is on.</param>
/// <param name="BuildingFloorCount">The number of floors in the building.</param>
public sealed record ExportedProperty(
    Guid Id,
    PropertyCategory Category,
    SyrianGovernorate? Governorate,
    string City,
    string? District,
    string? Street,
    string? HouseNumber,
    string? PostalCode,
    double? Latitude,
    double? Longitude,
    ExportedArea? LivingArea,
    ExportedArea? UsableArea,
    decimal? TotalRooms,
    int? BedroomCount,
    int? BathroomCount,
    FurnishingQuality? FurnishingQuality,
    IReadOnlyList<PropertyFeature> Features,
    int? ConstructionYear,
    int? LastModernizationYear,
    CommercialPropertySubtype? CommercialSubtype,
    ExportedArea? SalesArea,
    ExportedArea? TotalArea,
    int? ParkingSpaceCount,
    LegalTitleType? LegalTitleType,
    FinishingLevel? FinishingLevel,
    int? FloorNumber,
    int? BuildingFloorCount);

/// <param name="Id">The listing's identifier.</param>
/// <param name="SubjectType">What the listing advertises.</param>
/// <param name="SubjectId">The identifier of the advertised subject, such as a property.</param>
/// <param name="Status">Draft, published, paused, closed or suspended.</param>
/// <param name="PublishingRole">Whether the user published as owner or agent.</param>
/// <param name="TransactionIntent">Sale or rent.</param>
/// <param name="Headline">The headline.</param>
/// <param name="Description">What the publisher wrote about the property (ADR-0218).</param>
/// <param name="PriceIsOnRequest">Whether the price is given on request.</param>
/// <param name="PriceAmount">The asking price.</param>
/// <param name="PriceCurrency">The currency of the asking price.</param>
/// <param name="RentPeriod">What a rent is paid for.</param>
/// <param name="PriceIsNegotiable">Whether the publisher would take less (ADR-0242).</param>
/// <param name="AvailableFromDate">When the property becomes available.</param>
/// <param name="ClosureReason">Why the listing was closed.</param>
/// <param name="ModerationNote">The moderators' note to the publisher.</param>
/// <param name="FirstPublishedAt">When the listing was first published.</param>
/// <param name="ClosedAt">When the listing was closed; null for one closed before the time was recorded (ADR-0113).</param>
/// <param name="ContactAllowCalls">Whether visitors may call.</param>
/// <param name="ContactAllowWhatsApp">Whether visitors may write on WhatsApp.</param>
/// <param name="Photos">The listing's photos, without their files.</param>
/// <param name="DailyStatistics">Views and number reveals per day.</param>
/// <param name="Promotions">Periods in which the listing was featured.</param>
public sealed record ExportedListing(
    Guid Id,
    string SubjectType,
    Guid SubjectId,
    ListingStatus Status,
    PublishingRole? PublishingRole,
    TransactionIntent? TransactionIntent,
    string? Headline,
    string? Description,
    bool? PriceIsOnRequest,
    decimal? PriceAmount,
    string? PriceCurrency,
    RentPeriod? RentPeriod,
    bool PriceIsNegotiable,
    DateOnly? AvailableFromDate,
    ListingClosureReason? ClosureReason,
    string? ModerationNote,
    DateTimeOffset? FirstPublishedAt,
    DateTimeOffset? ClosedAt,
    bool? ContactAllowCalls,
    bool? ContactAllowWhatsApp,
    IReadOnlyList<ExportedPhoto> Photos,
    IReadOnlyList<ExportedDailyStatistics> DailyStatistics,
    IReadOnlyList<ExportedPromotion> Promotions);

/// <param name="Id">The photo's identifier.</param>
/// <param name="Position">The photo's place in the gallery.</param>
/// <param name="Format">The image format.</param>
/// <param name="SizeBytes">The stored size after metadata was stripped.</param>
/// <param name="UploadedAt">When the photo was uploaded.</param>
/// <param name="Fingerprint">How a photo looks, in 64 bits, to find copies of it (ADR-0313).</param>
public sealed record ExportedPhoto(
    Guid Id,
    int Position,
    ListingPhotoFormat Format,
    long SizeBytes,
    DateTimeOffset UploadedAt,
    long? Fingerprint);

/// <param name="Day">The day, in UTC.</param>
/// <param name="Views">Listing page views that day.</param>
/// <param name="ContactReveals">Phone number reveals that day.</param>
public sealed record ExportedDailyStatistics(
    DateOnly Day,
    int Views,
    int ContactReveals);

/// <param name="StartsAt">When the listing started being featured.</param>
/// <param name="EndsAt">When it stops being featured.</param>
public sealed record ExportedPromotion(
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt);

/// <param name="ListingId">The saved listing.</param>
/// <param name="CreatedAt">When it was saved.</param>
/// <param name="SavedPriceAmount">The price when it was saved (ADR-0226).</param>
/// <param name="SavedPriceCurrency">The currency of that price.</param>
/// <param name="SavedRentPeriod">What a rent was paid for then.</param>
public sealed record ExportedFavorite(
    Guid ListingId,
    DateTimeOffset CreatedAt,
    decimal? SavedPriceAmount = null,
    string? SavedPriceCurrency = null,
    RentPeriod? SavedRentPeriod = null);

/// <param name="Name">The name the user gave the search.</param>
/// <param name="Query">The search filters.</param>
/// <param name="CreatedAt">When the search was saved.</param>
/// <param name="AlertsEnabled">Whether email alerts are on.</param>
/// <param name="LastAlertedAt">When the last alert was sent.</param>
public sealed record ExportedSavedSearch(
    string Name,
    string Query,
    DateTimeOffset CreatedAt,
    bool AlertsEnabled,
    DateTimeOffset? LastAlertedAt);

/// <param name="SubjectType">Whether the review is of a contractor or an agency.</param>
/// <param name="SubjectId">The reviewed contractor or agency.</param>
/// <param name="Rating">The rating from 1 to 5.</param>
/// <param name="Comment">The comment.</param>
/// <param name="CreatedAt">When the review was written.</param>
public sealed record ExportedReview(
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    int Rating,
    string? Comment,
    DateTimeOffset CreatedAt);

/// <param name="SubjectType">Whether the review is of a contractor or an agency.</param>
/// <param name="SubjectId">The user's contractor profile or agency.</param>
/// <param name="Text">The answer.</param>
/// <param name="CreatedAt">When it was written or last changed.</param>
public sealed record ExportedReviewReply(
    ReviewSubjectType SubjectType,
    Guid SubjectId,
    string Text,
    DateTimeOffset CreatedAt);

/// <param name="Id">The contractor profile's identifier.</param>
/// <param name="Name">The business name.</param>
/// <param name="Description">The description.</param>
/// <param name="Governorate">The governorate.</param>
/// <param name="District">The district.</param>
/// <param name="Specialty">The trade.</param>
/// <param name="Phone">The contact number shown on the profile.</param>
/// <param name="IsPublished">Whether the profile is public.</param>
/// <param name="CreatedAt">When the profile was created.</param>
/// <param name="Photos">The photos of the contractor's work, without their files.</param>
/// <param name="DailyStatistics">How often visitors asked for the number, for each day; views are not counted here.</param>
public sealed record ExportedContractor(
    Guid Id,
    string Name,
    string? Description,
    string Governorate,
    string? District,
    ContractorSpecialty Specialty,
    string Phone,
    bool IsPublished,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ExportedPhoto> Photos,
    IReadOnlyList<ExportedDailyStatistics> DailyStatistics);

/// <param name="Id">The agency's identifier.</param>
/// <param name="Name">The agency's name.</param>
/// <param name="Description">The description.</param>
/// <param name="Governorate">The governorate.</param>
/// <param name="City">The city.</param>
/// <param name="VerificationStatus">Where verification stands.</param>
/// <param name="RegistrationNumber">The commercial registration number given for verification.</param>
/// <param name="VerificationNote">The moderators' note on the verification request.</param>
/// <param name="VerifiedAt">When the agency was verified.</param>
/// <param name="Packages">Listing packages granted to the agency.</param>
/// <param name="Projects">The agency's off-plan projects.</param>
public sealed record ExportedAgency(
    Guid Id,
    string Name,
    string? Description,
    string? Governorate,
    string City,
    AgencyVerificationStatus VerificationStatus,
    string? RegistrationNumber,
    string? VerificationNote,
    DateTimeOffset? VerifiedAt,
    IReadOnlyList<ExportedAgencyPackage> Packages,
    IReadOnlyList<ExportedOffPlanProject> Projects);

/// <param name="ListingQuota">How many listings the package allows.</param>
/// <param name="CreatedAt">When the package was granted.</param>
/// <param name="ExpiresAt">When the package ends.</param>
/// <param name="IsRevoked">Whether the package was revoked.</param>
/// <param name="RevokedAt">When it was revoked.</param>
public sealed record ExportedAgencyPackage(
    int ListingQuota,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    bool IsRevoked,
    DateTimeOffset? RevokedAt);

/// <param name="Id">The project's identifier.</param>
/// <param name="Name">The project's name.</param>
/// <param name="Description">The description.</param>
/// <param name="Governorate">The governorate.</param>
/// <param name="District">The district.</param>
/// <param name="ConstructionStatus">How far construction is.</param>
/// <param name="TotalUnits">The number of units.</param>
/// <param name="MinPriceUsd">The lowest unit price in US dollars.</param>
/// <param name="MaxPriceUsd">The highest unit price in US dollars.</param>
/// <param name="ExpectedCompletion">The expected completion date.</param>
/// <param name="IsPublished">Whether the project is public.</param>
/// <param name="CreatedAt">When the project was created.</param>
/// <param name="Photos">The project's photos, without their files.</param>
/// <param name="DailyStatistics">How often visitors asked for the number, for each day; views are not counted here.</param>
public sealed record ExportedOffPlanProject(
    Guid Id,
    string Name,
    string? Description,
    string Governorate,
    string District,
    ConstructionStatus ConstructionStatus,
    int TotalUnits,
    decimal? MinPriceUsd,
    decimal? MaxPriceUsd,
    DateOnly? ExpectedCompletion,
    bool IsPublished,
    DateTimeOffset CreatedAt,
    IReadOnlyList<ExportedPhoto> Photos,
    IReadOnlyList<ExportedDailyStatistics> DailyStatistics);

/// <param name="Id">The order's identifier.</param>
/// <param name="Product">What was paid for.</param>
/// <param name="ListingId">The listing the order was for.</param>
/// <param name="Amount">The amount.</param>
/// <param name="Currency">The currency.</param>
/// <param name="Method">How the user paid.</param>
/// <param name="PayerReference">The transfer or transaction reference the user entered.</param>
/// <param name="Status">Whether the order is pending, approved or rejected.</param>
/// <param name="CreatedAt">When the order was placed.</param>
/// <param name="DecisionNote">The moderators' note on the decision.</param>
/// <param name="DecidedAt">When the order was decided.</param>
public sealed record ExportedPaymentOrder(
    Guid Id,
    PaymentProduct Product,
    Guid ListingId,
    decimal Amount,
    string Currency,
    PaymentMethod Method,
    string PayerReference,
    PaymentOrderStatus Status,
    DateTimeOffset CreatedAt,
    string? DecisionNote,
    DateTimeOffset? DecidedAt);

/// <summary>Reads everything the platform stores about a user.</summary>
public interface IAccountDataExportStore
{
    public Task<AccountDataExport> ExportAsync(
        Guid userId,
        DateTimeOffset generatedAt,
        CancellationToken cancellationToken = default);
}

public static class ExportAccountDataErrors
{
    public static Error InvalidRequest { get; } =
        Error.Validation(
            "market.account_export.invalid_request",
            "The user identifier must be valid.");
}

/// <summary>Gives the signed-in user a copy of the data the platform holds about them.</summary>
public sealed class ExportAccountDataUseCase
{
    private readonly IAccountDataExportStore _store;
    private readonly TimeProvider _timeProvider;

    public ExportAccountDataUseCase(
        IAccountDataExportStore store,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(timeProvider);

        _store = store;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AccountDataExport>> ExecuteAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Result.Failure<AccountDataExport>(ExportAccountDataErrors.InvalidRequest);

        return Result.Success(
            await _store.ExportAsync(userId, _timeProvider.GetUtcNow(), cancellationToken));
    }
}
