using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Application.Payments;
using Diyarak.Market.Company;
using Diyarak.Market.Listing;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlModeratorReminderStore(PlatformDbContext context) : IModeratorReminderStore
{
    public Task<bool> WasRemindedAsync(DateOnly day, CancellationToken cancellationToken = default) =>
        context.MarketModeratorReminders.AnyAsync(reminder => reminder.Day == day, cancellationToken);

    public async Task<bool> TryClaimAsync(DateOnly day, CancellationToken cancellationToken = default)
    {
        int claimed = await context.Database.ExecuteSqlAsync(
            $"INSERT INTO market.moderator_reminders (day) VALUES ({day}) ON CONFLICT (day) DO NOTHING",
            cancellationToken);
        if (claimed == 0)
            return false;

        await context.MarketModeratorReminders.Where(reminder => reminder.Day < day).ExecuteDeleteAsync(cancellationToken);
        return true;
    }
}

/// <summary>The same conditions as the lists behind <c>/admin</c>, which a moderator opens after the message.</summary>
internal sealed class PostgreSqlWaitingWorkQuery(PlatformDbContext context) : IWaitingWorkQuery
{
    public async Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        int listings = await context.MarketListings.CountAsync(
            listing => listing.Status == (int)ListingStatus.PendingReview ||
                (listing.Status == (int)ListingStatus.Suspended && listing.ReviewRequestedAt != null) ||
                (listing.Status == (int)ListingStatus.Published && context.MarketListingChanges.Any(change => change.ListingId == listing.Id)) ||
                context.MarketListingReports.Any(report => report.ListingId == listing.Id && report.Resolution == null),
            cancellationToken);
        int agencies = await context.MarketAgencies.CountAsync(
            agency => agency.VerificationStatus == (int)AgencyVerificationStatus.Pending ||
                agency.ReviewRequestedAt != null ||
                (agency.SuspensionReason == null && context.MarketAgencyReports.Any(report => report.AgencyId == agency.Id)),
            cancellationToken);
        int projects = await context.MarketOffPlanProjects.CountAsync(
            project => project.ReviewRequestedAt != null ||
                (project.IsPublished && (project.ChangedWhat != null || context.MarketProjectReports.Any(report => report.ProjectId == project.Id))),
            cancellationToken);
        int contractors = await context.MarketContractors.CountAsync(
            contractor => contractor.ReviewRequestedAt != null ||
                (contractor.IsPublished && (contractor.ChangedWhat != null || context.MarketContractorReports.Any(report => report.ContractorId == contractor.Id))),
            cancellationToken);
        int payments = await context.MarketPaymentOrders.CountAsync(order => order.Status == (int)PaymentOrderStatus.Pending, cancellationToken);
        int reviews = await context.MarketReviews.CountAsync(
            review => context.MarketReviewReports.Any(report => report.ReviewId == review.Id),
            cancellationToken);
        int messages = await context.MarketSupportMessages.CountAsync(cancellationToken);

        int reusedNumbers = await PostgreSqlPublishingStopStore.ReusedNumbersToDecide(context)
            .Select(reused => reused.UserId)
            .Distinct()
            .CountAsync(cancellationToken);

        return listings + agencies + projects + contractors + payments + reviews + messages + reusedNumbers;
    }
}
