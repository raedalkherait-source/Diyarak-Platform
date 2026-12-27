using Diyarak.Market.Application.Moderation;
using Diyarak.Market.Company;

namespace Diyarak.Market.Application.Contractors;

/// <summary>
/// Decides whether publishing a draft profile sends it to moderators instead (ADR-0202), under the same
/// setting as for listings (ADR-0108). An account has one profile, so whoever publishes one for the first
/// time is a new publisher.
/// </summary>
public sealed class ContractorReviewPolicy(ReviewBeforePublicationMode mode)
{
    /// <summary>Whether moderators see what owners change after publication (ADR-0208).</summary>
    public bool NotesChanges => mode != ReviewBeforePublicationMode.Off;

    public bool RequiresReview(Contractor contractor)
    {
        ArgumentNullException.ThrowIfNull(contractor);
        return mode != ReviewBeforePublicationMode.Off && !contractor.WasPublished;
    }
}
