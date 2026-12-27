using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;

namespace Diyarak.Market.Application.OffPlanProjects;

/// <summary>
/// Decides whether publishing a draft project sends it to moderators instead (ADR-0193), under the same
/// setting as for listings (ADR-0108).
/// </summary>
public sealed class ProjectReviewPolicy(ReviewBeforePublicationMode mode)
{
    /// <summary>Whether moderators see what owners change after publication (ADR-0208).</summary>
    public bool NotesChanges => mode != ReviewBeforePublicationMode.Off;

    /// <param name="agency">The agency of the project.</param>
    /// <param name="project">The project to publish.</param>
    /// <param name="ofAgency">Every project of the agency.</param>
    public bool RequiresReview(Agency agency, OffPlanProject project, IReadOnlyList<OffPlanProject> ofAgency)
    {
        ArgumentNullException.ThrowIfNull(agency);
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(ofAgency);

        if (project.WasPublished || mode == ReviewBeforePublicationMode.Off)
            return false;

        // While one of its projects is suspended, an agency cannot publish the same thing under another name.
        return mode == ReviewBeforePublicationMode.All ||
            ofAgency.Any(other => other.SuspensionReason is not null) ||
            (!agency.IsVerified && !ofAgency.Any(other => other.WasPublished));
    }
}
