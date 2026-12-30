namespace Diyarak.Market.Application.Moderation;

/// <summary>A decision of a moderator about something that a user owns (ADR-0276). Says neither who decided nor why.</summary>
/// <param name="Id">The entry in the moderation log.</param>
/// <param name="Action">What was decided.</param>
/// <param name="SubjectId">The listing, project, agency, contractor or payment order.</param>
/// <param name="PageId">For a payment, its listing; otherwise the subject.</param>
/// <param name="Name">The headline of the listing, or the name.</param>
/// <param name="At">When it was decided.</param>
/// <param name="Details">The log's own facts, such as the featured time that was given back.</param>
public sealed record DecisionNewsItem(Guid Id, ModerationLogAction Action, Guid SubjectId, Guid PageId, string? Name, DateTimeOffset At, string? Details);

public interface IDecisionNewsQuery
{
    /// <summary>Decisions of the given kinds about what the user owns now, newest first.</summary>
    public Task<IReadOnlyList<DecisionNewsItem>> ListAsync(
        Guid ownerUserId, IReadOnlyCollection<ModerationLogAction> actions, DateTimeOffset since, int take, CancellationToken cancellationToken = default);
}

/// <summary>What the bell on the account page tells about decisions of moderators.</summary>
public sealed class ListDecisionNewsUseCase(IDecisionNewsQuery query, TimeProvider timeProvider)
{
    public const int Days = 14;
    public const int Maximum = 20;

    // More than are shown, because an earlier decision about the same thing is left out.
    private const int Read = 100;

    /// <summary>The decisions that owners also get an email about (ADR-0094).</summary>
    private static readonly ModerationLogAction[] Told =
    [
        ModerationLogAction.ListingSuspended, ModerationLogAction.ListingKeptSuspended, ModerationLogAction.ListingReinstated,
        ModerationLogAction.ListingApproved, ModerationLogAction.ListingRejected,
        ModerationLogAction.PaymentConfirmed, ModerationLogAction.PaymentRejected,
        ModerationLogAction.ProjectSuspended, ModerationLogAction.ProjectKeptSuspended, ModerationLogAction.ProjectReinstated,
        ModerationLogAction.ProjectApproved, ModerationLogAction.ProjectRejected,
        ModerationLogAction.ContractorSuspended, ModerationLogAction.ContractorKeptSuspended, ModerationLogAction.ContractorReinstated,
        ModerationLogAction.ContractorApproved, ModerationLogAction.ContractorRejected,
        ModerationLogAction.AgencySuspended, ModerationLogAction.AgencyKeptSuspended, ModerationLogAction.AgencyReinstated,
        ModerationLogAction.AgencyApproved,
        ModerationLogAction.AgencyVerified, ModerationLogAction.AgencyRejected,
        ModerationLogAction.AgencyPackageAssigned, ModerationLogAction.AgencyPackageRevoked,
    ];

    public async Task<IReadOnlyList<DecisionNewsItem>> ExecuteAsync(Guid ownerUserId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DecisionNewsItem> decisions =
            await query.ListAsync(ownerUserId, Told, timeProvider.GetUtcNow().AddDays(-Days), Read, cancellationToken);
        return [.. decisions.DistinctBy(item => (item.SubjectId, Matter(item.Action))).Take(Maximum)];
    }

    /// <summary>The verification of an agency and its packages are decided on their own; the latest of each counts.</summary>
    private static int Matter(ModerationLogAction action) => action switch
    {
        ModerationLogAction.AgencyVerified or ModerationLogAction.AgencyRejected => 1,
        ModerationLogAction.AgencyPackageAssigned or ModerationLogAction.AgencyPackageRevoked => 2,
        _ => 0,
    };
}
