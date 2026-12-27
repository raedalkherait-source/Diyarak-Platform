using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

public enum ProjectReportReason
{
    FraudOrScam = 1,
    IncorrectInformation = 2,
    Abandoned = 3,
    InappropriateContent = 4,
    Other = 5,
}

/// <summary>
/// A visitor's report on an off-plan project. Reports stay open until a moderator takes the project
/// down or dismisses them; both delete the reports (ADR-0191).
/// </summary>
public sealed class ProjectReport : AggregateRoot<Guid>
{
    public const int MaximumCommentLength = 500;

    public ProjectReport(
        Guid id,
        Guid projectId,
        ProjectReportReason reason,
        string? comment,
        DateTimeOffset createdAt)
        : base(id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Report identifier cannot be empty.", nameof(id));

        if (projectId == Guid.Empty)
            throw new ArgumentException("Project identifier cannot be empty.", nameof(projectId));

        if (!Enum.IsDefined(reason))
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported report reason.");

        string? trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

        if (trimmed is { Length: > MaximumCommentLength })
            throw new ArgumentException("Report comment is too long.", nameof(comment));

        ProjectId = projectId;
        Reason = reason;
        Comment = trimmed;
        CreatedAt = createdAt;
    }

    public Guid ProjectId { get; }

    public ProjectReportReason Reason { get; }

    public string? Comment { get; }

    public DateTimeOffset CreatedAt { get; }
}
