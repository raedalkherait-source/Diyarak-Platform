using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Contractors;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Application.Reviews;
using Diyarak.Market.Application.SupportMessages;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

[Collection(DatabaseTests.Name)]
public sealed class ModeratorReminderTests(PostgreSqlDatabase database)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [PostgreSqlFact]
    public async Task Everything_that_waits_counts_once_and_nothing_else_does()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IMarketListingRepository listings = services.GetRequiredService<IMarketListingRepository>();
        IListingReportRepository listingReports = services.GetRequiredService<IListingReportRepository>();
        IListingChangeStore changes = services.GetRequiredService<IListingChangeStore>();
        IAgencyRepository agencies = services.GetRequiredService<IAgencyRepository>();
        IContractorRepository contractors = services.GetRequiredService<IContractorRepository>();
        IReviewRepository reviews = services.GetRequiredService<IReviewRepository>();
        IWaitingWorkQuery work = services.GetRequiredService<IWaitingWorkQuery>();
        // Other tests leave things in this database.
        int expected = await work.CountAsync();

        // Listings.
        await AddAsync(listing => { }, waits: false);
        MarketListing published = await AddAsync(listing => listing.Publish(Now), waits: false);
        await AddAsync(listing => { listing.Publish(Now); listing.Suspend("السبب"); }, waits: false);
        await AddAsync(listing => listing.SubmitForReview(Now), waits: true);
        await AddAsync(listing => { listing.Publish(Now); listing.Suspend("السبب"); listing.RequestReview(Now); }, waits: true);
        for (int i = 0; i < 2; i++)
            await listingReports.AddAsync(new ListingReport(Guid.NewGuid(), published.Id, ListingReportReason.FraudOrScam, null, Now));
        await changes.RecordAsync(published.Id, ListingChange.Photos, null, Now);
        await ExpectAsync(+1);

        // An agency that waits for verification and is reported too.
        var agency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب", null, "Aleppo", "حلب");
        Assert.True(await agencies.TryAddAsync(agency));
        await ExpectAsync(0);
        var waitingAgency = Agency.Create(Guid.NewGuid(), Guid.NewGuid(), "مكتب آخر", null, "Aleppo", "حلب");
        waitingAgency.RequestVerification("123");
        Assert.True(await agencies.TryAddAsync(waitingAgency));
        await services.GetRequiredService<IAgencyReportRepository>().AddAsync(new AgencyReport(Guid.NewGuid(), waitingAgency.Id, AgencyReportReason.Other, null, Now));
        await ExpectAsync(+1);

        // A project and a contractor count while visitors see them.
        OffPlanProject draft = Project(), shown = Project();
        shown.Publish();
        IOffPlanProjectRepository projects = services.GetRequiredService<IOffPlanProjectRepository>();
        Assert.True(await projects.TryAddAsync(draft));
        Assert.True(await projects.TryAddAsync(shown));
        IProjectReportRepository projectReports = services.GetRequiredService<IProjectReportRepository>();
        await projectReports.AddAsync(new ProjectReport(Guid.NewGuid(), draft.Id, ProjectReportReason.Other, null, Now));
        await projectReports.AddAsync(new ProjectReport(Guid.NewGuid(), shown.Id, ProjectReportReason.Other, null, Now));
        await ExpectAsync(+1);
        var contractor = Contractor.Create(Guid.NewGuid(), Guid.NewGuid(), "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", Now);
        contractor.ConfirmPhone();
        contractor.SubmitForReview(Now);
        Assert.True(await contractors.TryAddAsync(contractor));
        await ExpectAsync(+1);

        // A payment, a reported review and a message.
        Assert.True(await services.GetRequiredService<IPaymentOrderStore>().TryAddAsync(PaymentOrder.Create(
            Guid.NewGuid(), published.PublisherUserId, PaymentProduct.FeaturedListing7Days, published.Id, new PaymentPrice(50_000m, "SYP"), PaymentMethod.BankTransfer, "REF12345", Now)));
        await ExpectAsync(+1);
        var review = Review.Create(Guid.NewGuid(), Guid.NewGuid(), agency.Id, ReviewSubjectType.Agency, 1, null, Now);
        Assert.True(await reviews.TryAddAsync(review));
        await ExpectAsync(0);
        for (int i = 0; i < 2; i++)
            await services.GetRequiredService<IReviewReportRepository>().AddAsync(new ReviewReport(Guid.NewGuid(), review.Id, ReviewReportReason.Fake, null, Now));
        await ExpectAsync(+1);
        await services.GetRequiredService<ISupportMessageStore>().AddAsync(new SupportMessage(Guid.NewGuid(), SupportTopic.Inquiry, "س", "c", "t", Now));
        await ExpectAsync(+1);

        async Task ExpectAsync(int more) => Assert.Equal(expected += more, await work.CountAsync());

        async Task<MarketListing> AddAsync(Action<MarketListing> prepare, bool waits)
        {
            var listing = new MarketListing(Guid.NewGuid(), Guid.NewGuid(), new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            listing.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            listing.SetHeadline(new ListingHeadline("شقة"));
            listing.SetPrice(ListingPrice.OnRequest());
            prepare(listing);
            await listings.AddAsync(listing);
            await ExpectAsync(waits ? 1 : 0);
            return listing;
        }

        OffPlanProject Project() =>
            OffPlanProject.Create(Guid.NewGuid(), agency.Id, "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, Now);
    }

    [PostgreSqlFact]
    public async Task One_of_several_instances_takes_the_day()
    {
        var day = new DateOnly(2026, 12, 27);

        bool[] claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => InScopeAsync(store => store.TryClaimAsync(day))));

        Assert.Single(claims, claimed => claimed);
        Assert.True(await InScopeAsync(store => store.WasRemindedAsync(day)));
        Assert.False(await InScopeAsync(store => store.WasRemindedAsync(day.AddDays(1))));
        Assert.True(await InScopeAsync(store => store.TryClaimAsync(day.AddDays(1))));
        Assert.False(await InScopeAsync(store => store.WasRemindedAsync(day)));
    }

    private async Task<bool> InScopeAsync(Func<IModeratorReminderStore, Task<bool>> run)
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        return await run(scope.ServiceProvider.GetRequiredService<IModeratorReminderStore>());
    }
}
