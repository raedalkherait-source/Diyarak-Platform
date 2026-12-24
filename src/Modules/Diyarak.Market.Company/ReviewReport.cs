using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

public enum ReviewReportReason
{
    Abusive = 1,
    PersonalInformation = 2,
    Fake = 3,
    Advertising = 4,
    Other = 5,
}

/// <summary>
/// A visitor's report that a review breaks the rules. Reports stay open until a moderator removes
/// the review or dismisses them; both delete the reports.
/// </summary>
public sealed class ReviewReport : AggregateRoot<Guid>
{
    public const int MaximumCommentLength = 500;

    public ReviewReport(
        Guid id,
        Guid reviewId,
        ReviewReportReason reason,
        string? comment,
        DateTimeOffset createdAt)
        : base(id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Report identifier cannot be empty.", nameof(id));

        if (reviewId == Guid.Empty)
            throw new ArgumentException("Review identifier cannot be empty.", nameof(reviewId));

        if (!Enum.IsDefined(reason))
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unsupported report reason.");

        string? trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();

        if (trimmed is { Length: > MaximumCommentLength })
            throw new ArgumentException("Report comment is too long.", nameof(comment));

        ReviewId = reviewId;
        Reason = reason;
        Comment = trimmed;
        CreatedAt = createdAt;
    }

    public Guid ReviewId { get; }

    public ReviewReportReason Reason { get; }

    public string? Comment { get; }

    public DateTimeOffset CreatedAt { get; }
}
