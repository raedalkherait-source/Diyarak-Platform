using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

public enum ContractorReportReason
{
    FraudOrScam = 1,
    IncorrectInformation = 2,

    /// <summary>The profile shows the number of somebody else, for example of the person reporting it.</summary>
    WrongPhone = 3,
    InappropriateContent = 4,
    Other = 5,
}

/// <summary>
/// A visitor's report on a contractor. Reports stay open until a moderator takes the contractor
/// down or dismisses them; both delete the reports (ADR-0194).
/// </summary>
public sealed class ContractorReport : AggregateRoot<Guid>
{
    public const int MaximumCommentLength = 500;

    public ContractorReport(
        Guid id,
        Guid contractorId,
        ContractorReportReason reason,
        string? comment,
        DateTimeOffset createdAt)
        : base(id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Report identifier cannot be empty.", nameof(id));

        if (contractorId == Guid.Empty)
            throw new ArgumentException("Contractor identifier cannot be empty.", nameof(contractorId));

        if (!Enum.IsDefined(reason))
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported report reason.");

        string? trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

        if (trimmed is { Length: > MaximumCommentLength })
            throw new ArgumentException("Report comment is too long.", nameof(comment));

        ContractorId = contractorId;
        Reason = reason;
        Comment = trimmed;
        CreatedAt = createdAt;
    }

    public Guid ContractorId { get; }

    public ContractorReportReason Reason { get; }

    public string? Comment { get; }

    public DateTimeOffset CreatedAt { get; }
}
