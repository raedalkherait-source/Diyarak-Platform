using Diyarak.Market.Application;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.PriceReports;
using Diyarak.Market.Application.Reviews;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Diyarak.Platform.Persistence.PostgreSql.Identity;
using Diyarak.Platform.Persistence.PostgreSql.Market;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Diyarak.Platform.Persistence.PostgreSql;

public static class PersistenceServiceCollectionExtensions
{
    /// <summary>
    /// PostgreSQL accepts 100 connections by default, and the driver would take all of them. Then the
    /// server refuses the next ones, those of the backup too. With fewer, requests wait for their turn (ADR-0150).
    /// </summary>
    internal const int DefaultMaximumConnections = 40;

    public static IServiceCollection AddPostgreSqlPersistence(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        connectionString = LimitConnections(connectionString);

        services.AddDbContext<PlatformDbContext>(
            options =>
            {
                options.UseNpgsql(
                    connectionString,
                    npgsqlOptions =>
                    {
                        npgsqlOptions.EnableRetryOnFailure(
                            maxRetryCount: 3,
                            maxRetryDelay:
                                TimeSpan.FromSeconds(5),
                            errorCodesToAdd: null);
                    });
            });

        services.AddScoped<
            IExternalIdentityResolver,
            PostgreSqlExternalIdentityResolver>();

        services.AddScoped<
            IEmailVerificationChallengeRepository,
            PostgreSqlEmailVerificationChallengeRepository>();

        services.AddScoped<
            IEmailAccountRepository,
            PostgreSqlEmailAccountRepository>();

        services.AddScoped<
            IEmailTransferRepository,
            PostgreSqlEmailTransferRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IAccountTransferRepository,
            PostgreSqlEmailTransferRepository>();

        services.AddScoped<
            IIdentityUnitOfWork,
            PostgreSqlIdentityUnitOfWork>();

        services.AddScoped<
            IUserSessionRepository,
            PostgreSqlUserSessionRepository>();

        services.AddScoped<
            ISignInDataRetentionStore,
            PostgreSqlSignInDataRetentionStore>();

        services.AddScoped<
            IMarketListingRepository,
            PostgreSqlMarketListingRepository>();

        services.AddScoped<
            IPublishedListingQuery,
            PostgreSqlPublishedListingQuery>();

        services.AddScoped<
            IPropertyExistenceChecker,
            PostgreSqlPropertyExistenceChecker>();

        services.AddScoped<
            IPropertyListingAuthorizationChecker,
            PostgreSqlPropertyListingAuthorizationChecker>();

        services.AddScoped<
            IMarketPropertyRepository,
            PostgreSqlMarketPropertyRepository>();

        services.AddScoped<
            IAccountEmailLookup,
            PostgreSqlAccountEmailLookup>();

        services.AddScoped<Diyarak.Market.Application.Reviews.IReviewEmailStore, PostgreSqlReviewEmailStore>();
        services.AddScoped<IContactPhoneRepository, PostgreSqlContactPhoneRepository>();
        services.AddScoped<IContactPhoneLookup>(provider => provider.GetRequiredService<IContactPhoneRepository>());

        services.AddScoped<
            IListingPhotoRepository,
            PostgreSqlListingPhotoRepository>();

        services.AddScoped<
            IProjectPhotoRepository,
            PostgreSqlProjectPhotoRepository>();

        services.AddScoped<
            IContractorPhotoRepository,
            PostgreSqlContractorPhotoRepository>();

        services.AddScoped<
            IPhotoFileDeletionStore,
            PostgreSqlPhotoFileDeletionStore>();

        services.AddScoped<
            ISystemStatusStore,
            PostgreSqlSystemStatusStore>();

        services.AddScoped<PostgreSqlListingReportRepository>();
        services.AddScoped<IListingReportRepository>(
            provider => provider.GetRequiredService<PostgreSqlListingReportRepository>());
        services.AddScoped<IListingModerationQuery>(
            provider => provider.GetRequiredService<PostgreSqlListingReportRepository>());

        services.AddScoped<
            Diyarak.Market.Application.Favorites.IListingFavoriteStore,
            PostgreSqlListingFavoriteStore>();

        services.AddScoped<
            Diyarak.Market.Application.SavedSearches.ISavedSearchStore,
            PostgreSqlSavedSearchStore>();

        services.AddScoped<
            Diyarak.Market.Application.Statistics.IListingStatisticsStore,
            PostgreSqlListingStatisticsStore>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IAgencyRepository,
            PostgreSqlAgencyRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IAgencyPackageRepository,
            PostgreSqlAgencyPackageRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IActiveListingCounter,
            PostgreSqlActiveListingCounter>();

        services.AddScoped<
            Diyarak.Market.Application.BulkImport.IImportedListingQuery,
            PostgreSqlImportedListingQuery>();

        services.AddScoped<
            Diyarak.Market.Application.OffPlanProjects.IOffPlanProjectRepository,
            PostgreSqlOffPlanProjectRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IAgencyDirectoryQuery,
            PostgreSqlAgencyDirectoryQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Contractors.IContractorDirectoryQuery,
            PostgreSqlContractorDirectoryQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IAgencyNameQuery,
            PostgreSqlAgencyNameQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IAgencyReportRepository,
            PostgreSqlAgencyReportRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Contractors.IContractorReportRepository,
            PostgreSqlContractorReportRepository>();

        services.AddScoped<
            Diyarak.Market.Application.OffPlanProjects.IProjectReportRepository,
            PostgreSqlProjectReportRepository>();

        services.AddScoped<
            IAreaPriceReportQuery,
            PostgreSqlAreaPriceReportQuery>();

        services.AddScoped<
            IUnusualPriceQuery,
            PostgreSqlUnusualPriceQuery>();

        services.AddScoped<
            IAcceptedPriceStore,
            PostgreSqlAcceptedPriceStore>();

        services.AddScoped<
            Diyarak.Market.Application.Contractors.IContractorRepository,
            PostgreSqlContractorRepository>();

        services.AddScoped<
            IReviewRepository,
            PostgreSqlReviewRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Payments.IPaymentOrderStore,
            PostgreSqlPaymentOrderStore>();

        services.AddScoped<
            Diyarak.Market.Application.Payments.IListingPromotionStore,
            PostgreSqlListingPromotionStore>();

        services.AddScoped<
            IDraftListingDeletionStore,
            PostgreSqlDraftListingDeletionStore>();

        services.AddScoped<
            Diyarak.Market.Application.Accounts.IAccountErasureStore,
            PostgreSqlAccountErasureStore>();

        services.AddScoped<
            Diyarak.Market.Application.Accounts.IReturnedAccountQuery,
            PostgreSqlReturnedAccountQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Accounts.IAccountDataExportStore,
            PostgreSqlAccountDataExportStore>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IModerationLog,
            PostgreSqlModerationLog>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IOwnerNoticeOutbox,
            PostgreSqlOwnerNoticeOutbox>();

        services.AddScoped<
            Diyarak.Market.Application.Reviews.IReviewModerationQuery,
            PostgreSqlReviewModerationQuery>();
        services.AddScoped<
            Diyarak.Market.Application.Reviews.IReviewNewsQuery,
            PostgreSqlReviewNewsQuery>();
        services.AddScoped<
            Diyarak.Market.Application.Moderation.IDecisionNewsQuery,
            PostgreSqlDecisionNewsQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Reviews.IReviewReportRepository,
            PostgreSqlReviewReportRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IModeratorRepository,
            PostgreSqlModeratorRepository>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IPublishingStopStore,
            PostgreSqlPublishingStopStore>();

        services.AddScoped<Diyarak.Market.Application.Moderation.IContractorPhotoCopyStore, PostgreSqlContractorPhotoCopyStore>();
        services.AddScoped<Diyarak.Market.Application.Moderation.IProjectPhotoCopyStore, PostgreSqlProjectPhotoCopyStore>();
        services.AddScoped<
            Diyarak.Market.Application.Moderation.IPhotoCopyStore,
            PostgreSqlPhotoCopyStore>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IAccountDirectory,
            PostgreSqlAccountDirectory>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IPublicationHistory,
            PostgreSqlPublicationHistory>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IListingChangeStore,
            PostgreSqlListingChangeStore>();

        services.AddScoped<
            Diyarak.Market.Application.SupportMessages.ISupportMessageStore,
            PostgreSqlSupportMessageStore>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IModeratorReminderStore,
            PostgreSqlModeratorReminderStore>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IWaitingWorkQuery,
            PostgreSqlWaitingWorkQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Moderation.IProfileChangeStore,
            PostgreSqlProfileChangeStore>();

        services.AddScoped<
            Diyarak.Market.Application.IStaleListingQuery,
            PostgreSqlStaleListingQuery>();
        services.AddScoped<
            Diyarak.Market.Application.Agencies.IEndingPackageQuery,
            PostgreSqlEndingPackageQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IAgencyModerationQuery,
            PostgreSqlAgencyModerationQuery>();

        services.AddScoped<
            Diyarak.Market.Application.Agencies.IAgencyClosureStore,
            PostgreSqlAgencyClosureStore>();

        services.AddScoped<
            IMarketTransactionRunner,
            PostgreSqlMarketTransactionRunner>();

        return services;
    }

    /// <summary>Sets the limit, unless the connection string has one of its own.</summary>
    internal static string LimitConnections(string connectionString)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        if (!builder.Keys.Contains("Maximum Pool Size", StringComparer.OrdinalIgnoreCase))
            builder.MaxPoolSize = DefaultMaximumConnections;

        return builder.ConnectionString;
    }
}
