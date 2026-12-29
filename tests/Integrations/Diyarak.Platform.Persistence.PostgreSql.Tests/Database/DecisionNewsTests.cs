using Diyarak.Market.Application;
using Diyarak.Market.Application.Agencies;
using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.OffPlanProjects;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Diyarak.Platform.Listing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Platform.Persistence.PostgreSql.Tests.Database;

/// <summary>Decisions of moderators in their owners' bell (ADR-0276).</summary>
[Collection(DatabaseTests.Name)]
public sealed class DecisionNewsTests(PostgreSqlDatabase database)
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 9, 0, 0, TimeSpan.Zero);
    private static readonly ModerationLogAction[] Any = Enum.GetValues<ModerationLogAction>();

    [PostgreSqlFact]
    public async Task Owners_find_decisions_about_everything_they_own_and_nothing_else()
    {
        await using AsyncServiceScope scope = database.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        IModerationLog log = services.GetRequiredService<IModerationLog>();
        Guid owner = Guid.NewGuid(), stranger = Guid.NewGuid();
        MarketListing listing = await AddListingAsync(owner), foreign = await AddListingAsync(stranger);
        var order = PaymentOrder.Create(Guid.NewGuid(), owner, PaymentProduct.FeaturedListing7Days, listing.Id, new PaymentPrice(500m, "SYP"), PaymentMethod.BankTransfer, "REF1", Now);
        Assert.True(await services.GetRequiredService<IPaymentOrderStore>().TryAddAsync(order));
        var agency = Agency.Create(Guid.NewGuid(), owner, "مكتب القرار", null, "Aleppo", "حلب");
        Assert.True(await services.GetRequiredService<IAgencyRepository>().TryAddAsync(agency));
        OffPlanProject project = OffPlanProject.Create(Guid.NewGuid(), agency.Id, "أبراج", null, "Aleppo", "الفرقان", ConstructionStatus.Planned, 10, null, null, null, Now);
        Assert.True(await services.GetRequiredService<IOffPlanProjectRepository>().TryAddAsync(project));
        var contractor = Contractor.Create(Guid.NewGuid(), owner, "مقاول", null, "Aleppo", null, ContractorSpecialty.Painting, "+963944111222", Now);
        Assert.True(await services.GetRequiredService<Diyarak.Market.Application.Contractors.IContractorRepository>().TryAddAsync(contractor));

        await LogAsync(ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, listing.Id, 1);
        await LogAsync(ModerationLogAction.PaymentConfirmed, ModerationLogSubject.PaymentOrder, order.Id, 2);
        await LogAsync(ModerationLogAction.AgencyVerified, ModerationLogSubject.Agency, agency.Id, 3);
        await LogAsync(ModerationLogAction.ProjectApproved, ModerationLogSubject.Project, project.Id, 4);
        await LogAsync(ModerationLogAction.ContractorRejected, ModerationLogSubject.Contractor, contractor.Id, 5);
        await LogAsync(ModerationLogAction.ListingSuspended, ModerationLogSubject.Listing, foreign.Id, 1);
        // Too old, and of another kind with the id of the listing.
        await LogAsync(ModerationLogAction.ListingApproved, ModerationLogSubject.Listing, listing.Id, 15 * 24);
        await LogAsync(ModerationLogAction.AccountTransferStarted, ModerationLogSubject.Account, listing.Id, 1);

        IDecisionNewsQuery query = services.GetRequiredService<IDecisionNewsQuery>();
        IReadOnlyList<DecisionNewsItem> found = await query.ListAsync(owner, Any, Now.AddDays(-14), 100);

        Assert.Equal(
            [
                (ModerationLogAction.ListingSuspended, listing.Id, "شقة"),
                (ModerationLogAction.PaymentConfirmed, listing.Id, "شقة"),
                (ModerationLogAction.AgencyVerified, agency.Id, "مكتب القرار"),
                (ModerationLogAction.ProjectApproved, project.Id, "أبراج"),
                (ModerationLogAction.ContractorRejected, contractor.Id, "مقاول"),
            ],
            found.Select(item => (item.Action, item.PageId, item.Name!)));
        Assert.Equal(ModerationLogAction.PaymentConfirmed, Assert.Single(await query.ListAsync(owner, [ModerationLogAction.PaymentConfirmed], Now.AddDays(-14), 100)).Action);
        Assert.Single(await query.ListAsync(stranger, Any, Now.AddDays(-14), 100));
        Assert.Empty(await query.ListAsync(Guid.NewGuid(), Any, Now.AddDays(-14), 100));

        Task LogAsync(ModerationLogAction action, ModerationLogSubject type, Guid subject, int hoursAgo) =>
            log.AppendAsync(ModerationLogEntries.Create(Now.AddHours(-hoursAgo), Guid.NewGuid(), action, type, subject));

        async Task<MarketListing> AddListingAsync(Guid publisher)
        {
            var added = new MarketListing(Guid.NewGuid(), publisher, new ListingSubjectReference(Guid.NewGuid(), MarketListingSubjectTypes.Property));
            added.SetContext(new ListingContext(PublishingRole.Owner, TransactionIntent.Sell));
            added.SetHeadline(new ListingHeadline("شقة"));
            await services.GetRequiredService<IMarketListingRepository>().AddAsync(added);
            return added;
        }
    }
}
