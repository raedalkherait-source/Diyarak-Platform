using System.Net.Http.Headers;
using System.Security.Claims;
using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Favorites;
using Diyarak.Market.Application.Photos;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SavedSearches;
using Diyarak.Market.Application.Statistics;
using Diyarak.Platform.Identity;
using Diyarak.Platform.Identity.Application;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Diyarak.Api.Tests;

internal class TestApiFactoryBase : WebApplicationFactory<Program>
{
    internal const string TestIssuer = "https://issuer.example.test";
    internal const string TestAudience = "diyarak-api";
    internal static readonly SymmetricSecurityKey TestSigningKey = new(Enumerable.Range(7, 32).Select(static v => (byte)v).ToArray());
    protected const string Issuer = TestIssuer;
    protected const string Audience = TestAudience;
    protected static SymmetricSecurityKey SigningKey => TestSigningKey;

    public HttpClient ClientFor(Guid userId)
    {
        HttpClient client = CreateClient();
        DateTime now = DateTime.UtcNow;
        string token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Issuer,
            Audience = Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddMinutes(5),
            TokenType = "at+jwt",
            Subject = new ClaimsIdentity([new Claim("sub", userId.ToString("D"))]),
            SigningCredentials = new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256),
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Postgres"] = "Host=localhost;Port=5432;Database=diyarak_tests;Username=test;Password=test",
                ["Authentication:Enabled"] = "true",
                ["Authentication:Issuer"] = Issuer,
                ["Authentication:Audience"] = Audience,
            }));
        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            RegisterDefaultStubs(services);
            ConfigureTestServices(services);
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = Issuer };
                configuration.SigningKeys.Add(SigningKey);
                options.Configuration = configuration;
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });
        });
    }

    protected virtual void ConfigureTestServices(IServiceCollection services) { }

    public static void RegisterDefaultStubs(IServiceCollection services)
    {
        services.RemoveAll<IExternalIdentityResolver>();
        services.AddSingleton<IExternalIdentityResolver>(new DirectResolver());
        services.RemoveAll<IMarketListingRepository>();
        services.AddSingleton<IMarketListingRepository>(new EmptyListingRepository());
        services.RemoveAll<IMarketPropertyRepository>();
        services.AddSingleton<IMarketPropertyRepository>(new AnyProperty());
        services.RemoveAll<IListingPhotoRepository>();
        services.AddSingleton<IListingPhotoRepository>(new EmptyListingPhotoRepository());
        services.RemoveAll<IProjectPhotoRepository>();
        services.AddSingleton<IProjectPhotoRepository>(new EmptyListingPhotoRepository());
        services.RemoveAll<IContractorPhotoRepository>();
        services.AddSingleton<IContractorPhotoRepository>(new EmptyListingPhotoRepository());
        services.RemoveAll<IAgencyRepository>();
        services.AddSingleton<IAgencyRepository>(new EmptyAgencyRepository());
        services.RemoveAll<IAgencyPackageRepository>();
        services.AddSingleton<IAgencyPackageRepository>(new EmptyPackageRepository());
        services.RemoveAll<IAgencyModerationQuery>();
        services.AddSingleton<IAgencyModerationQuery>(new EmptyAgencyModerationQuery());
        services.RemoveAll<IActiveListingCounter>();
        services.AddSingleton<IActiveListingCounter>(new ZeroActiveListingCounter());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IPublicationHistory>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IPublicationHistory>(new StubPublicationHistory());
        services.RemoveAll<IContractorRepository>();
        services.AddSingleton<IContractorRepository>(new EmptyContractorRepository());
        services.RemoveAll<IReviewRepository>();
        services.AddSingleton<IReviewRepository>(new EmptyReviewRepository());
        services.RemoveAll<Diyarak.Market.Application.Reviews.IReviewModerationQuery>();
        services.AddSingleton<Diyarak.Market.Application.Reviews.IReviewModerationQuery>(new EmptyReviewRepository());
        services.RemoveAll<Diyarak.Market.Application.Reviews.IReviewNewsQuery>();
        services.AddSingleton<Diyarak.Market.Application.Reviews.IReviewNewsQuery>(new EmptyReviewRepository());
        services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyDirectoryQuery>();
        services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyDirectoryQuery>(new EmptyAgencyDirectoryQuery());
        services.RemoveAll<Diyarak.Market.Application.Contractors.IContractorDirectoryQuery>();
        services.AddSingleton<Diyarak.Market.Application.Contractors.IContractorDirectoryQuery>(new EmptyContractorDirectoryQuery());
        services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyNameQuery>();
        services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyNameQuery>(new EmptyAgencyNameQuery());
        services.RemoveAll<Diyarak.Market.Application.Agencies.IAgencyReportRepository>();
        services.AddSingleton<Diyarak.Market.Application.Agencies.IAgencyReportRepository>(new EmptyAgencyReportRepository());
        services.RemoveAll<Diyarak.Market.Application.Contractors.IContractorReportRepository>();
        services.AddSingleton<Diyarak.Market.Application.Contractors.IContractorReportRepository>(new EmptyContractorReportRepository());
        services.RemoveAll<Diyarak.Market.Application.OffPlanProjects.IProjectReportRepository>();
        services.AddSingleton<Diyarak.Market.Application.OffPlanProjects.IProjectReportRepository>(new EmptyProjectReportRepository());
        services.RemoveAll<Diyarak.Market.Application.Reviews.IReviewReportRepository>();
        services.AddSingleton<Diyarak.Market.Application.Reviews.IReviewReportRepository>(new EmptyReviewReportRepository());
        services.RemoveAll<IListingFavoriteStore>();
        services.AddSingleton<IListingFavoriteStore>(new NullFavoriteStore());
        services.RemoveAll<IMarketTransactionRunner>();
        services.AddSingleton<IMarketTransactionRunner>(new PassThroughTransactionRunner());
        var moderators = new InMemoryModerators();
        services.RemoveAll<Diyarak.Market.Application.Moderation.IModeratorRepository>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IModeratorRepository>(moderators);
        services.RemoveAll<Diyarak.Market.Application.Reviews.IReviewEmailStore>();
        services.AddSingleton<Diyarak.Market.Application.Reviews.IReviewEmailStore>(new InMemoryReviewEmails());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IPublishingStopStore>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IPublishingStopStore>(new InMemoryPublishingStops());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IContractorPhotoCopyStore>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IContractorPhotoCopyStore>(new NoPagePhotoCopies());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IProjectPhotoCopyStore>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IProjectPhotoCopyStore>(new NoPagePhotoCopies());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IPhotoCopyStore>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IPhotoCopyStore>(new NoPhotoCopies());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IAccountDirectory>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IAccountDirectory>(moderators);
        services.RemoveAll<Diyarak.Market.Application.Moderation.IModerationLog>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IModerationLog>(new InMemoryModerationLog());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IOwnerNoticeOutbox>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IOwnerNoticeOutbox>(new RecordingOwnerNoticeOutbox());
        services.RemoveAll<IListingStatisticsStore>();
        services.AddSingleton<IListingStatisticsStore>(new CountingRequestStore());
        services.RemoveAll<ISavedSearchAlertNotifier>();
        services.AddSingleton<ISavedSearchAlertNotifier>(new NullAlertNotifier());
        services.RemoveAll<IOtpSender>();
        services.AddSingleton<IOtpSender>(new NullOtpSender());
        services.RemoveAll<IEmailChangeNotifier>();
        services.AddSingleton<IEmailChangeNotifier>(new NullEmailChangeNotifier());
        services.AddAccountTransfers();
        services.RemoveAll<IAccessTokenIssuer>();
        services.AddSingleton<IAccessTokenIssuer>(new NullAccessTokenIssuer());
        services.RemoveAll<IAccountEmailLookup>();
        services.AddSingleton<IAccountEmailLookup>(new NullEmailLookup());
        services.RemoveAll<Diyarak.Market.Application.Photos.IPhotoFileDeletionStore>();
        services.AddSingleton<Diyarak.Market.Application.Photos.IPhotoFileDeletionStore>(new InMemoryPhotoFileDeletions());
        services.RemoveAll<Diyarak.Market.Application.Moderation.ISystemStatusStore>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.ISystemStatusStore>(new StubSystemStatusStore());
        services.RemoveAll<Diyarak.Market.Application.Accounts.IReturnedAccountQuery>();
        services.AddSingleton<Diyarak.Market.Application.Accounts.IReturnedAccountQuery>(new NoReturnedAccounts());
        services.RemoveAll<Diyarak.Market.Application.Payments.IListingPromotionStore>();
        services.AddSingleton<Diyarak.Market.Application.Payments.IListingPromotionStore>(new InMemoryPromotions());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IWaitingWorkQuery>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IWaitingWorkQuery>(new ThreeThingsWait());
        services.RemoveAll<Diyarak.Market.Application.Moderation.IDecisionNewsQuery>();
        services.AddSingleton<Diyarak.Market.Application.Moderation.IDecisionNewsQuery>(new InMemoryDecisionNews());
        services.RemoveAll<IStaleListingQuery>();
        services.AddSingleton<IStaleListingQuery>(new StubStaleListingQuery());
        services.RemoveAll<Diyarak.Market.Application.Agencies.IEndingPackageQuery>();
        services.AddSingleton<Diyarak.Market.Application.Agencies.IEndingPackageQuery>(new NoEndingPackages());
    }
}
