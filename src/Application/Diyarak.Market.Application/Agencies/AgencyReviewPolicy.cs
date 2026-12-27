using Diyarak.Market.Application.Moderation;

namespace Diyarak.Market.Application.Agencies;

/// <summary>
/// Decides whether the name of a new agency, or a new name, waits for moderators (ADR-0203), under the same
/// setting as for listings (ADR-0108).
/// </summary>
public sealed class AgencyReviewPolicy(ReviewBeforePublicationMode mode)
{
    public bool HoldsNewNames => mode != ReviewBeforePublicationMode.Off;
}
