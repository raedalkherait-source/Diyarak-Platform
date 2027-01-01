using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql;

public sealed class PlatformDbContext(
    DbContextOptions<PlatformDbContext> options)
    : DbContext(options)
{
    internal DbSet<ExternalIdentityMappingRecord> ExternalIdentityMappings =>
        Set<ExternalIdentityMappingRecord>();

    internal DbSet<EmailVerificationChallengeRecord> EmailVerificationChallenges =>
        Set<EmailVerificationChallengeRecord>();

    internal DbSet<EmailAccountRecord> EmailAccounts =>
        Set<EmailAccountRecord>();

    internal DbSet<UserSessionRecord> UserSessions =>
        Set<UserSessionRecord>();

    internal DbSet<MarketListingRecord> MarketListings =>
        Set<MarketListingRecord>();

    internal DbSet<MarketListingPhotoRecord> MarketListingPhotos =>
        Set<MarketListingPhotoRecord>();

    internal DbSet<ErasedAccountRecord> ErasedAccounts =>
        Set<ErasedAccountRecord>();

    internal DbSet<MarketBackupStateRecord> MarketBackupStates =>
        Set<MarketBackupStateRecord>();

    internal DbSet<MarketProjectPhotoRecord> MarketProjectPhotos =>
        Set<MarketProjectPhotoRecord>();

    internal DbSet<MarketContractorPhotoRecord> MarketContractorPhotos =>
        Set<MarketContractorPhotoRecord>();

    internal DbSet<MarketPhotoFileDeletionRecord> MarketPhotoFileDeletions =>
        Set<MarketPhotoFileDeletionRecord>();

    internal DbSet<MarketModeratorReminderRecord> MarketModeratorReminders =>
        Set<MarketModeratorReminderRecord>();

    internal DbSet<MarketSupportMessageRecord> MarketSupportMessages =>
        Set<MarketSupportMessageRecord>();

    internal DbSet<MarketListingChangeRecord> MarketListingChanges =>
        Set<MarketListingChangeRecord>();

    internal DbSet<MarketAcceptedPriceRecord> MarketAcceptedPrices =>
        Set<MarketAcceptedPriceRecord>();

    internal DbSet<MarketListingReportRecord> MarketListingReports =>
        Set<MarketListingReportRecord>();

    internal DbSet<MarketListingFavoriteRecord> MarketListingFavorites =>
        Set<MarketListingFavoriteRecord>();

    internal DbSet<MarketSavedSearchRecord> MarketSavedSearches =>
        Set<MarketSavedSearchRecord>();

    internal DbSet<MarketListingDailyStatisticsRecord> MarketListingDailyStatistics =>
        Set<MarketListingDailyStatisticsRecord>();

    internal DbSet<MarketAgencyRecord> MarketAgencies =>
        Set<MarketAgencyRecord>();

    internal DbSet<MarketAgencyPackageRecord> MarketAgencyPackages =>
        Set<MarketAgencyPackageRecord>();

    internal DbSet<MarketPaymentOrderRecord> MarketPaymentOrders =>
        Set<MarketPaymentOrderRecord>();

    internal DbSet<MarketListingPromotionRecord> MarketListingPromotions =>
        Set<MarketListingPromotionRecord>();

    internal DbSet<MarketOffPlanProjectRecord> MarketOffPlanProjects =>
        Set<MarketOffPlanProjectRecord>();

    internal DbSet<MarketContractorRecord> MarketContractors =>
        Set<MarketContractorRecord>();

    internal DbSet<MarketReviewRecord> MarketReviews =>
        Set<MarketReviewRecord>();

    internal DbSet<MarketAgencyReportRecord> MarketAgencyReports =>
        Set<MarketAgencyReportRecord>();

    internal DbSet<MarketContractorReportRecord> MarketContractorReports =>
        Set<MarketContractorReportRecord>();

    internal DbSet<MarketProjectReportRecord> MarketProjectReports =>
        Set<MarketProjectReportRecord>();

    internal DbSet<MarketReviewReportRecord> MarketReviewReports =>
        Set<MarketReviewReportRecord>();

    internal DbSet<MarketModerationLogRecord> MarketModerationLog =>
        Set<MarketModerationLogRecord>();

    internal DbSet<EmailTransferRecord> EmailTransfers =>
        Set<EmailTransferRecord>();

    internal DbSet<MarketReviewEmailStopRecord> MarketReviewEmailStops =>
        Set<MarketReviewEmailStopRecord>();

    internal DbSet<MarketContactPhoneRecord> MarketContactPhones =>
        Set<MarketContactPhoneRecord>();

    internal DbSet<MarketStoppedListingRecord> MarketStoppedListings =>
        Set<MarketStoppedListingRecord>();

    internal DbSet<MarketPublishingStopRecord> MarketPublishingStops =>
        Set<MarketPublishingStopRecord>();

    internal DbSet<MarketReusedNumberRecord> MarketReusedNumbers =>
        Set<MarketReusedNumberRecord>();

    internal DbSet<MarketClearedNumberRecord> MarketClearedNumbers =>
        Set<MarketClearedNumberRecord>();

    internal DbSet<MarketModeratorRecord> MarketModerators =>
        Set<MarketModeratorRecord>();

    internal DbSet<MarketOwnerNoticeRecord> MarketOwnerNotices =>
        Set<MarketOwnerNoticeRecord>();

    internal DbSet<MarketPropertyRecord> MarketProperties =>
        Set<MarketPropertyRecord>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfiguration(
            new ExternalIdentityMappingRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new EmailVerificationChallengeRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new EmailAccountRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new EmailTransferRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new UserSessionRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketListingRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketPropertyRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketListingPhotoRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketProjectPhotoRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketContractorPhotoRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketPhotoFileDeletionRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketBackupStateRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new ErasedAccountRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketListingReportRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketListingChangeRecordConfiguration());
        modelBuilder.ApplyConfiguration(
            new MarketAcceptedPriceRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketSupportMessageRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketModeratorReminderRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketListingFavoriteRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketSavedSearchRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketListingDailyStatisticsRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketAgencyRecordConfiguration());
        modelBuilder.ApplyConfiguration(
            new MarketAgencyPackageRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketPaymentOrderRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketListingPromotionRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketOffPlanProjectRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketContractorRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketReviewRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketReviewReportRecordConfiguration());
        modelBuilder.ApplyConfiguration(
            new MarketAgencyReportRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketContractorReportRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketProjectReportRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketModerationLogRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketPublishingStopRecordConfiguration());
        modelBuilder.ApplyConfiguration(
            new MarketStoppedListingRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketReusedNumberRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketClearedNumberRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketModeratorRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketContactPhoneRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketReviewEmailStopRecordConfiguration());

        modelBuilder.ApplyConfiguration(
            new MarketOwnerNoticeRecordConfiguration());
    }
}
