using Diyarak.Market.Application.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class PostgreSqlDecisionNewsQuery(PlatformDbContext db) : IDecisionNewsQuery
{
    public async Task<IReadOnlyList<DecisionNewsItem>> ListAsync(
        Guid ownerUserId, IReadOnlyCollection<ModerationLogAction> actions, DateTimeOffset since, int take, CancellationToken cancellationToken = default)
    {
        int[] told = [.. actions.Select(action => (int)action)];

        var owned = db.MarketListings.AsNoTracking().Where(listing => listing.PublisherUserId == ownerUserId)
            .Select(listing => new { Type = (int)ModerationLogSubject.Listing, listing.Id, PageId = listing.Id, Name = listing.Headline })
            .Concat(db.MarketPaymentOrders.AsNoTracking().Where(order => order.UserId == ownerUserId)
                .Join(db.MarketListings, order => order.ListingId, listing => listing.Id, (order, listing) =>
                    new { Type = (int)ModerationLogSubject.PaymentOrder, order.Id, PageId = listing.Id, Name = listing.Headline }))
            .Concat(db.MarketAgencies.AsNoTracking().Where(agency => agency.OwnerUserId == ownerUserId)
                .Select(agency => new { Type = (int)ModerationLogSubject.Agency, agency.Id, PageId = agency.Id, Name = (string?)agency.Name }))
            .Concat(db.MarketOffPlanProjects.AsNoTracking()
                .Where(project => db.MarketAgencies.Any(agency => agency.Id == project.AgencyId && agency.OwnerUserId == ownerUserId))
                .Select(project => new { Type = (int)ModerationLogSubject.Project, project.Id, PageId = project.Id, Name = (string?)project.Name }))
            .Concat(db.MarketContractors.AsNoTracking().Where(contractor => contractor.OwnerUserId == ownerUserId)
                .Select(contractor => new { Type = (int)ModerationLogSubject.Contractor, contractor.Id, PageId = contractor.Id, Name = (string?)contractor.Name }));

        var rows = await db.MarketModerationLog.AsNoTracking()
            .Where(entry => entry.OccurredAt >= since && told.Contains(entry.Action))
            .Join(owned, entry => new { Type = entry.SubjectType, Id = entry.SubjectId }, thing => new { thing.Type, thing.Id }, (entry, thing) => new
            {
                entry.Id,
                entry.Action,
                entry.SubjectId,
                thing.PageId,
                thing.Name,
                entry.OccurredAt,
                entry.Details,
            })
            .OrderByDescending(row => row.OccurredAt)
            .ThenBy(row => row.Id)
            .Take(take)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new DecisionNewsItem(row.Id, (ModerationLogAction)row.Action, row.SubjectId, row.PageId, row.Name, row.OccurredAt, row.Details))];
    }
}
