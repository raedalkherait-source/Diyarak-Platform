using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using Diyarak.Platform.Domain.Primitives;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// Reads, without tracking, the user's own rows from the tables <see cref="PostgreSqlAccountErasureStore"/> clears, and
/// maps them to the export. Stored integers become their enum names when serialised.
/// </summary>
internal sealed class PostgreSqlAccountDataExportStore
    : IAccountDataExportStore
{
    private readonly PlatformDbContext _context;

    public PostgreSqlAccountDataExportStore(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<AccountDataExport> ExportAsync(
        Guid userId,
        DateTimeOffset generatedAt,
        CancellationToken cancellationToken = default)
    {
        List<EmailAccountRecord> emailAccounts = await _context.EmailAccounts.AsNoTracking()
            .Where(account => account.UserId == userId)
            .OrderBy(account => account.CreatedAt)
            .ToListAsync(cancellationToken);

        string? contactPhone = await _context.MarketContactPhones.AsNoTracking()
            .Where(phone => phone.UserId == userId)
            .Select(phone => phone.PhoneNumber)
            .SingleOrDefaultAsync(cancellationToken);

        List<UserSessionRecord> sessions = await _context.UserSessions.AsNoTracking()
            .Where(session => session.UserId == userId)
            .OrderBy(session => session.CreatedAt)
            .ToListAsync(cancellationToken);

        List<MarketPropertyRecord> properties = await _context.MarketProperties.AsNoTracking()
            .Where(property => property.OwnerUserId == userId)
            .OrderBy(property => property.Id)
            .ToListAsync(cancellationToken);

        List<ExportedListing> listings = await ExportListingsAsync(userId, cancellationToken);

        List<MarketListingFavoriteRecord> favorites = await _context.MarketListingFavorites.AsNoTracking()
            .Where(favorite => favorite.UserId == userId)
            .OrderBy(favorite => favorite.CreatedAt)
            .ToListAsync(cancellationToken);

        List<MarketSavedSearchRecord> savedSearches = await _context.MarketSavedSearches.AsNoTracking()
            .Where(search => search.UserId == userId)
            .OrderBy(search => search.CreatedAt)
            .ToListAsync(cancellationToken);

        List<MarketReviewRecord> reviews = await _context.MarketReviews.AsNoTracking()
            .Where(review => review.AuthorUserId == userId)
            .OrderBy(review => review.CreatedAt)
            .ToListAsync(cancellationToken);

        List<MarketContractorRecord> contractors = await _context.MarketContractors.AsNoTracking()
            .Where(contractor => contractor.OwnerUserId == userId)
            .OrderBy(contractor => contractor.CreatedAt)
            .ToListAsync(cancellationToken);
        List<Guid> contractorIds = [.. contractors.Select(contractor => contractor.Id)];
        ILookup<Guid, MarketListingDailyStatisticsRecord> contractorRequests = await DailyStatisticsAsync(contractorIds, cancellationToken);
        ILookup<Guid, MarketContractorPhotoRecord> contractorPhotos = (await _context.MarketContractorPhotos.AsNoTracking()
                .Where(photo => contractorIds.Contains(photo.ListingId))
                .OrderBy(photo => photo.Position)
                .ToListAsync(cancellationToken))
            .ToLookup(photo => photo.ListingId);

        List<MarketReviewRecord> answered = await _context.MarketReviews.AsNoTracking()
            .Where(review => review.Reply != null &&
                (contractorIds.Contains(review.SubjectId) ||
                 _context.MarketAgencies.Any(agency => agency.OwnerUserId == userId && agency.Id == review.SubjectId)))
            .OrderBy(review => review.RepliedAt)
            .ToListAsync(cancellationToken);

        List<MarketPaymentOrderRecord> paymentOrders = await _context.MarketPaymentOrders.AsNoTracking()
            .Where(order => order.UserId == userId)
            .OrderBy(order => order.CreatedAt)
            .ToListAsync(cancellationToken);

        MarketPublishingStopRecord? stop = await _context.MarketPublishingStops.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.UserId == userId, cancellationToken);
        List<MarketClearedNumberRecord> cleared = await _context.MarketClearedNumbers.AsNoTracking()
            .Where(number => number.UserId == userId)
            .OrderBy(number => number.ClearedAt)
            .ToListAsync(cancellationToken);

        return new AccountDataExport(
            generatedAt,
            userId,
            [.. emailAccounts.Select(account => new ExportedEmailAccount(account.Email, account.CreatedAt))],
            contactPhone,
            [.. sessions.Select(session => new ExportedSession(
                session.CreatedAt,
                session.LastRotatedAt,
                session.ExpiresAt,
                session.RevokedAt,
                session.Browser?.ToString(),
                session.Platform?.ToString()))],
            [.. properties.Select(ToExport)],
            listings,
            [.. favorites.Select(favorite => new ExportedFavorite(
                favorite.ListingId,
                favorite.CreatedAt,
                favorite.SavedPriceAmount,
                favorite.SavedPriceCurrency,
                (RentPeriod?)favorite.SavedPricePeriod))],
            [.. savedSearches.Select(search => new ExportedSavedSearch(
                search.Name,
                search.Query,
                search.CreatedAt,
                search.AlertsEnabled,
                search.LastAlertedAt))],
            [.. reviews.Select(review => new ExportedReview(
                (ReviewSubjectType)review.SubjectType,
                review.SubjectId,
                review.Rating,
                review.Comment,
                review.CreatedAt))],
            [.. answered.Select(review => new ExportedReviewReply(
                (ReviewSubjectType)review.SubjectType,
                review.SubjectId,
                review.Reply!,
                review.RepliedAt!.Value))],
            [.. contractors.Select(contractor => new ExportedContractor(
                contractor.Id,
                contractor.Name,
                contractor.Description,
                contractor.Governorate,
                contractor.District,
                (ContractorSpecialty)contractor.Specialty,
                contractor.Phone,
                contractor.IsPublished,
                contractor.CreatedAt,
                [.. contractorPhotos[contractor.Id].Select(ToExport)],
                [.. contractorRequests[contractor.Id].Select(ToExport)]))],
            await ExportAgencyAsync(userId, cancellationToken),
            [.. paymentOrders.Select(order => new ExportedPaymentOrder(
                order.Id,
                (PaymentProduct)order.Product,
                order.ListingId,
                order.Amount,
                order.Currency,
                (PaymentMethod)order.Method,
                order.PayerReference,
                (PaymentOrderStatus)order.Status,
                order.CreatedAt,
                order.DecisionNote,
                order.DecidedAt))],
            stop is null ? null : new ExportedPublishingStop(stop.StoppedAt, stop.Reason, stop.NumberKeys, stop.PhotoFingerprints),
            [.. cleared.Select(number => new ExportedClearedNumber(number.NumberKey, number.ClearedAt))],
            await _context.MarketReviewEmailStops.AsNoTracking().AnyAsync(candidate => candidate.UserId == userId, cancellationToken));
    }

    private async Task<List<ExportedListing>> ExportListingsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        List<MarketListingRecord> listings = await _context.MarketListings.AsNoTracking()
            .Where(listing => listing.PublisherUserId == userId)
            .OrderBy(listing => listing.FirstPublishedAt)
            .ThenBy(listing => listing.Id)
            .ToListAsync(cancellationToken);
        List<Guid> listingIds = [.. listings.Select(listing => listing.Id)];

        ILookup<Guid, MarketListingPhotoRecord> photos = (await _context.MarketListingPhotos.AsNoTracking()
                .Where(photo => listingIds.Contains(photo.ListingId))
                .OrderBy(photo => photo.Position)
                .ToListAsync(cancellationToken))
            .ToLookup(photo => photo.ListingId);
        ILookup<Guid, MarketListingDailyStatisticsRecord> statistics = await DailyStatisticsAsync(listingIds, cancellationToken);
        ILookup<Guid, MarketListingPromotionRecord> promotions = (await _context.MarketListingPromotions.AsNoTracking()
                .Where(promotion => listingIds.Contains(promotion.ListingId))
                .OrderBy(promotion => promotion.StartsAt)
                .ToListAsync(cancellationToken))
            .ToLookup(promotion => promotion.ListingId);

        return [.. listings.Select(listing => new ExportedListing(
            listing.Id,
            listing.SubjectType,
            listing.SubjectId,
            (ListingStatus)listing.Status,
            (PublishingRole?)listing.PublishingRole,
            (TransactionIntent?)listing.TransactionIntent,
            listing.Headline,
            listing.Description,
            listing.PriceIsOnRequest,
            listing.PriceAmount,
            listing.PriceCurrency,
            (RentPeriod?)listing.PricePeriod,
            listing.PriceIsNegotiable,
            listing.AvailableFromDate,
            (ListingClosureReason?)listing.ClosureReason,
            listing.ModerationNote,
            listing.FirstPublishedAt,
            listing.ClosedAt,
            listing.ContactAllowCalls,
            listing.ContactAllowWhatsApp,
            [.. photos[listing.Id].Select(ToExport)],
            [.. statistics[listing.Id].Select(ToExport)],
            [.. promotions[listing.Id].Select(promotion => new ExportedPromotion(promotion.StartsAt, promotion.EndsAt))]))];
    }

    private async Task<ExportedAgency?> ExportAgencyAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        MarketAgencyRecord? agency = await _context.MarketAgencies.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.OwnerUserId == userId, cancellationToken);
        if (agency is null)
            return null;

        List<MarketAgencyPackageRecord> packages = await _context.MarketAgencyPackages.AsNoTracking()
            .Where(package => package.AgencyId == agency.Id)
            .OrderBy(package => package.CreatedAt)
            .ToListAsync(cancellationToken);
        List<MarketOffPlanProjectRecord> projects = await _context.MarketOffPlanProjects.AsNoTracking()
            .Where(project => project.AgencyId == agency.Id)
            .OrderBy(project => project.CreatedAt)
            .ToListAsync(cancellationToken);

        List<Guid> projectIds = [.. projects.Select(project => project.Id)];
        ILookup<Guid, MarketProjectPhotoRecord> photos = (await _context.MarketProjectPhotos.AsNoTracking()
                .Where(photo => projectIds.Contains(photo.ListingId))
                .OrderBy(photo => photo.Position)
                .ToListAsync(cancellationToken))
            .ToLookup(photo => photo.ListingId);

        ILookup<Guid, MarketListingDailyStatisticsRecord> requests = await DailyStatisticsAsync(projectIds, cancellationToken);

        return new ExportedAgency(
            agency.Id,
            agency.Name,
            agency.Description,
            agency.Governorate,
            agency.City,
            (AgencyVerificationStatus)agency.VerificationStatus,
            agency.RegistrationNumber,
            agency.VerificationNote,
            agency.VerifiedAt,
            [.. packages.Select(package => new ExportedAgencyPackage(
                package.ListingQuota,
                package.CreatedAt,
                package.ExpiresAt,
                package.IsRevoked,
                package.RevokedAt))],
            [.. projects.Select(project => new ExportedOffPlanProject(
                project.Id,
                project.Name,
                project.Description,
                project.Governorate,
                project.District,
                (ConstructionStatus)project.ConstructionStatus,
                project.TotalUnits,
                project.MinPriceUsd,
                project.MaxPriceUsd,
                project.ExpectedCompletion,
                project.IsPublished,
                project.CreatedAt,
                [.. photos[project.Id].Select(ToExport)],
                [.. requests[project.Id].Select(ToExport)]))]);
    }

    private async Task<ILookup<Guid, MarketListingDailyStatisticsRecord>> DailyStatisticsAsync(List<Guid> pageIds, CancellationToken cancellationToken) =>
        (await _context.MarketListingDailyStatistics.AsNoTracking()
            .Where(day => pageIds.Contains(day.ListingId))
            .OrderBy(day => day.Day)
            .ToListAsync(cancellationToken))
        .ToLookup(day => day.ListingId);

    private static ExportedDailyStatistics ToExport(MarketListingDailyStatisticsRecord day) => new(day.Day, day.Views, day.ContactReveals);

    private static ExportedPhoto ToExport(MarketPhotoRecord photo) =>
        new(photo.Id, photo.Position, (ListingPhotoFormat)photo.Format, photo.SizeBytes, photo.UploadedAt, photo.Fingerprint);

    private static ExportedProperty ToExport(
        MarketPropertyRecord property) =>
        new(
            property.Id,
            (PropertyCategory)property.Category,
            (SyrianGovernorate?)property.Governorate,
            property.City,
            property.District,
            property.Street,
            property.HouseNumber,
            property.PostalCode,
            property.Latitude,
            property.Longitude,
            Area(property.LivingAreaValue, property.LivingAreaUnit),
            Area(property.UsableAreaValue, property.UsableAreaUnit),
            property.TotalRooms,
            property.BedroomCount,
            property.BathroomCount,
            (FurnishingQuality?)property.FurnishingQuality,
            [.. property.Features.Select(feature => (PropertyFeature)feature)],
            property.ConstructionYear,
            property.LastModernizationYear,
            (CommercialPropertySubtype?)property.CommercialSubtype,
            Area(property.SalesAreaValue, property.SalesAreaUnit),
            Area(property.TotalAreaValue, property.TotalAreaUnit),
            property.ParkingSpaceCount,
            (LegalTitleType?)property.LegalTitleType,
            (FinishingLevel?)property.FinishingLevel,
            property.FloorNumber,
            property.BuildingFloorCount);

    private static ExportedArea? Area(
        decimal? value,
        int? unit) =>
        value is { } amount && unit is { } areaUnit
            ? new ExportedArea(amount, (AreaUnit)areaUnit)
            : null;
}
