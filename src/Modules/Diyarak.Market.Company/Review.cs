using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Company;

public enum ReviewSubjectType
{
    Contractor = 1,
    Agency = 2,
}

/// <summary>What the owner of the reviewed profile answers in public (ADR-0256).</summary>
public sealed record ReviewReply(string Text, DateTimeOffset CreatedAt);

public sealed class Review : AggregateRoot<Guid>
{
    public const int MinimumRating = 1;
    public const int MaximumRating = 5;
    public const int MaximumCommentLength = 1000;

    private Review(Guid id, Guid authorUserId, Guid subjectId, ReviewSubjectType subjectType)
        : base(id)
    {
        if (authorUserId == Guid.Empty)
            throw new ArgumentException("A review needs an author.", nameof(authorUserId));
        if (subjectId == Guid.Empty)
            throw new ArgumentException("A review needs a subject.", nameof(subjectId));
        if (!Enum.IsDefined(subjectType))
            throw new ArgumentException("Invalid subject type.", nameof(subjectType));

        AuthorUserId = authorUserId;
        SubjectId = subjectId;
        SubjectType = subjectType;
    }

    public Guid AuthorUserId { get; }

    public Guid SubjectId { get; }

    public ReviewSubjectType SubjectType { get; }

    public int Rating { get; private set; }

    public string? Comment { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public ReviewReply? Reply { get; private set; }

    public static Review Create(
        Guid id,
        Guid authorUserId,
        Guid subjectId,
        ReviewSubjectType subjectType,
        int rating,
        string? comment,
        DateTimeOffset createdAt)
    {
        var review = new Review(id, authorUserId, subjectId, subjectType)
        {
            CreatedAt = createdAt,
        };
        review.SetRatingAndComment(rating, comment);
        return review;
    }

    public static Review Restore(
        Guid id,
        Guid authorUserId,
        Guid subjectId,
        ReviewSubjectType subjectType,
        int rating,
        string? comment,
        DateTimeOffset createdAt,
        ReviewReply? reply = null)
    {
        var review = new Review(id, authorUserId, subjectId, subjectType)
        {
            Reply = reply,
            Rating = rating,
            Comment = comment,
            CreatedAt = createdAt,
        };
        return review;
    }

    /// <summary>Answers the review, in place of an earlier answer.</summary>
    public void SetReply(string text, DateTimeOffset now)
    {
        if (Clean(text, nameof(text)) is not { } reply)
            throw new ArgumentException("A reply needs a text.", nameof(text));
        Reply = new ReviewReply(reply, now);
    }

    public void RemoveReply() => Reply = null;

    private void SetRatingAndComment(int rating, string? comment)
    {
        if (rating is < MinimumRating or > MaximumRating)
            throw new ArgumentException($"Rating must be between {MinimumRating} and {MaximumRating}.", nameof(rating));

        Comment = Clean(comment, nameof(comment));
        Rating = rating;
    }

    private static string? Clean(string? text, string name)
    {
        string? trimmed = text?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return null;
        if (trimmed.Length > MaximumCommentLength)
            throw new ArgumentException($"The text exceeds {MaximumCommentLength} characters.", name);
        return trimmed.Any(c => char.IsControl(c) && c is not '\n' and not '\r')
            ? throw new ArgumentException("The text contains control characters.", name)
            : trimmed;
    }
}
