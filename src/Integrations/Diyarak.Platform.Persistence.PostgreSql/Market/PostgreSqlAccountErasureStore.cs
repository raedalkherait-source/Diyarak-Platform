using Diyarak.Market.Application.Accounts;
using Diyarak.Market.Company;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

/// <summary>
/// Erases a user's rows with a single <see cref="DbContext.SaveChangesAsync(CancellationToken)"/>,
/// so either everything goes or nothing does. Rows are loaded and removed through the change
/// tracker so concurrency tokens are honoured; a user's data is small enough for that.
/// </summary>
internal sealed class PostgreSqlAccountErasureStore
    : IAccountErasureStore
{
    private readonly PlatformDbContext _context;

    public PostgreSqlAccountErasureStore(
        PlatformDbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    public async Task<AccountErasure> EraseAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        MarketAgencyRecord? agency = await _context.MarketAgencies
            .SingleOrDefaultAsync(candidate => candidate.OwnerUserId == userId, cancellationToken);
        if (agency is { SuspensionReason: null })
        {
            _context.Entry(agency).State = EntityState.Detached;
            return new AccountErasure(AccountErasureStatus.AgencyOwned, []);
        }

        // Its owner cannot close a suspended agency (ADR-0196), so it goes with the account.
        IReadOnlyList<string> projectPhotoFiles = agency is null
            ? []
            : await PostgreSqlAgencyClosureStore.StageAsync(_context, agency, cancellationToken);

        List<MarketListingRecord> listings = await _context.MarketListings
            .Where(listing => listing.PublisherUserId == userId)
            .ToListAsync(cancellationToken);
        List<Guid> listingIds = [.. listings.Select(listing => listing.Id)];

        List<MarketListingPhotoRecord> photos = await _context.MarketListingPhotos
            .Where(photo => listingIds.Contains(photo.ListingId))
            .ToListAsync(cancellationToken);

        List<MarketContractorRecord> contractors = await _context.MarketContractors
            .Where(contractor => contractor.OwnerUserId == userId)
            .ToListAsync(cancellationToken);
        List<Guid> contractorIds = [.. contractors.Select(contractor => contractor.Id)];

        List<string> emails = await _context.EmailAccounts
            .Where(account => account.UserId == userId)
            .Select(account => account.Email)
            .ToListAsync(cancellationToken);

        _context.MarketListings.RemoveRange(listings);
        _context.MarketListingPhotos.RemoveRange(photos);
        _context.QueuePhotoFileDeletions(photos.Select(photo => photo.StorageKey));
        _context.MarketContractors.RemoveRange(contractors);
        List<MarketContractorPhotoRecord> contractorPhotos = await _context.MarketContractorPhotos
            .Where(photo => contractorIds.Contains(photo.ListingId))
            .ToListAsync(cancellationToken);
        List<string> contractorPhotoFiles = [.. contractorPhotos.Select(photo => photo.StorageKey)];
        _context.MarketContractorPhotos.RemoveRange(contractorPhotos);
        _context.QueuePhotoFileDeletions(contractorPhotoFiles);
        _context.MarketContractorReports.RemoveRange(
            await _context.MarketContractorReports
                .Where(report => contractorIds.Contains(report.ContractorId))
                .ToListAsync(cancellationToken));

        // Other users' favorites of the deleted listings go too, as do the listings' statistics,
        // promotion periods, reports and notices to the publisher: nothing is left for them to point at.
        _context.MarketListingFavorites.RemoveRange(
            await _context.MarketListingFavorites
                .Where(favorite => favorite.UserId == userId || listingIds.Contains(favorite.ListingId))
                .ToListAsync(cancellationToken));
        _context.MarketListingDailyStatistics.RemoveRange(
            await _context.MarketListingDailyStatistics
                .Where(statistics => listingIds.Contains(statistics.ListingId) || contractorIds.Contains(statistics.ListingId))
                .ToListAsync(cancellationToken));
        _context.MarketListingPromotions.RemoveRange(
            await _context.MarketListingPromotions
                .Where(promotion => listingIds.Contains(promotion.ListingId))
                .ToListAsync(cancellationToken));
        _context.MarketListingReports.RemoveRange(
            await _context.MarketListingReports
                .Where(report => listingIds.Contains(report.ListingId))
                .ToListAsync(cancellationToken));

        // Notices about the user's payments (ADR-0115) go as well: the orders stay below, without them.
        List<MarketPaymentOrderRecord> orders = await _context.MarketPaymentOrders
            .Where(order => order.UserId == userId)
            .ToListAsync(cancellationToken);
        List<Guid> noticeSubjectIds = [userId, .. listingIds, .. contractorIds, .. orders.Select(order => order.Id)];
        _context.MarketOwnerNotices.RemoveRange(
            await _context.MarketOwnerNotices
                .Where(notice => noticeSubjectIds.Contains(notice.SubjectId))
                .ToListAsync(cancellationToken));
        _context.MarketProperties.RemoveRange(
            await _context.MarketProperties
                .Where(property => property.OwnerUserId == userId)
                .ToListAsync(cancellationToken));
        _context.MarketSavedSearches.RemoveRange(
            await _context.MarketSavedSearches
                .Where(search => search.UserId == userId)
                .ToListAsync(cancellationToken));
        await _context.RemoveReviewsAsync(
            _context.MarketReviews
                .Where(review =>
                    review.AuthorUserId == userId ||
                    (review.SubjectType == (int)ReviewSubjectType.Contractor && contractorIds.Contains(review.SubjectId))),
            cancellationToken);

        // Payment orders are accounting records: they stay, but no longer identify the payer.
        foreach (MarketPaymentOrderRecord order in orders)
            order.UserId = Guid.Empty;

        _context.UserSessions.RemoveRange(
            await _context.UserSessions
                .Where(session => session.UserId == userId)
                .ToListAsync(cancellationToken));
        _context.EmailTransfers.RemoveRange(
            await _context.EmailTransfers
                .Where(transfer => transfer.UserId == userId)
                .ToListAsync(cancellationToken));
        _context.MarketContactPhones.RemoveRange(
            await _context.MarketContactPhones
                .Where(phone => phone.UserId == userId)
                .ToListAsync(cancellationToken));
        _context.MarketReviewEmailStops.RemoveRange(
            await _context.MarketReviewEmailStops
                .Where(stop => stop.UserId == userId)
                .ToListAsync(cancellationToken));
        _context.MarketPublishingStops.RemoveRange(
            await _context.MarketPublishingStops
                .Where(stop => stop.UserId == userId)
                .ToListAsync(cancellationToken));
        _context.MarketClearedNumbers.RemoveRange(
            await _context.MarketClearedNumbers
                .Where(number => number.UserId == userId)
                .ToListAsync(cancellationToken));
        // A moderator role ends with the account (ADR-0107).
        _context.MarketModerators.RemoveRange(
            await _context.MarketModerators
                .Where(moderator => moderator.UserId == userId)
                .ToListAsync(cancellationToken));
        _context.ExternalIdentityMappings.RemoveRange(
            await _context.ExternalIdentityMappings
                .Where(mapping => mapping.UserId == userId)
                .ToListAsync(cancellationToken));
        _context.EmailVerificationChallenges.RemoveRange(
            await _context.EmailVerificationChallenges
                .Where(challenge => emails.Contains(challenge.Email))
                .ToListAsync(cancellationToken));
        _context.EmailAccounts.RemoveRange(
            await _context.EmailAccounts
                .Where(account => account.UserId == userId)
                .ToListAsync(cancellationToken));

        // Repeats the deletion if a restored backup brings the account back (ADR-0164).
        if (!await _context.ErasedAccounts.AnyAsync(erased => erased.UserId == userId, cancellationToken))
            _context.ErasedAccounts.Add(new ErasedAccountRecord { UserId = userId });

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.LostRace())
        {
            _context.ChangeTracker.Clear();
            return new AccountErasure(AccountErasureStatus.ConcurrentModification, []);
        }

        return new AccountErasure(
            AccountErasureStatus.Erased,
            [.. photos.Select(photo => photo.StorageKey), .. projectPhotoFiles, .. contractorPhotoFiles]);
    }
}
