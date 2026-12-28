using Diyarak.Market.Company;

namespace Diyarak.Platform.Persistence.PostgreSql.Market;

internal sealed class MarketReviewRecord
{
    public Guid Id { get; set; }

    public Guid AuthorUserId { get; set; }

    public Guid SubjectId { get; set; }

    public int SubjectType { get; set; }

    public int Rating { get; set; }

    public string? Comment { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>What the owner of the profile answered, with <see cref="RepliedAt"/> (ADR-0256).</summary>
    public string? Reply { get; set; }

    public DateTimeOffset? RepliedAt { get; set; }

    internal Review ToReview() => Review.Restore(
        Id, AuthorUserId, SubjectId, (ReviewSubjectType)SubjectType, Rating, Comment, CreatedAt,
        Reply is { } text && RepliedAt is { } at ? new ReviewReply(text, at) : null);
}
