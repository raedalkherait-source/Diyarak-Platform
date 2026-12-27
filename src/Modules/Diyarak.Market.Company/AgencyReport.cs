using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

public enum AgencyReportReason
{
    FraudOrScam = 1,
    IncorrectInformation = 2,

    /// <summary>It uses the name of another agency, for example of the person reporting it.</summary>
    Impersonation = 3,
    InappropriateContent = 4,
    Other = 5,
}

/// <summary>
/// A visitor's report on an agency. Reports stay open until a moderator takes the agency
/// down or dismisses them; both delete the reports (ADR-0196).
/// </summary>
public sealed class AgencyReport : AggregateRoot<Guid>
{
    public const int MaximumCommentLength = 500;

    public AgencyReport(
        Guid id,
        Guid agencyId,
        AgencyReportReason reason,
        string? comment,
        DateTimeOffset createdAt)
        : base(id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Report identifier cannot be empty.", nameof(id));

        if (agencyId == Guid.Empty)
            throw new ArgumentException("Agency identifier cannot be empty.", nameof(agencyId));

        if (!Enum.IsDefined(reason))
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported report reason.");

        string? trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

        if (trimmed is { Length: > MaximumCommentLength })
            throw new ArgumentException("Report comment is too long.", nameof(comment));

        AgencyId = agencyId;
        Reason = reason;
        Comment = trimmed;
        CreatedAt = createdAt;
    }

    public Guid AgencyId { get; }

    public AgencyReportReason Reason { get; }

    public string? Comment { get; }

    public DateTimeOffset CreatedAt { get; }
}
