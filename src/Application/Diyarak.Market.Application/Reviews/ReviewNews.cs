using Diyarak.Market.Company;

namespace Diyarak.Market.Application.Reviews;

/// <summary>A review or an answer that somebody has not necessarily seen (ADR-0257).</summary>
/// <param name="ReviewId">The review.</param>
/// <param name="SubjectType">Whether it is about a contractor or an agency.</param>
/// <param name="SubjectId">The contractor or agency.</param>
/// <param name="SubjectName">Their name.</param>
/// <param name="Rating">The rating from 1 to 5.</param>
/// <param name="At">When the review or the answer was written.</param>
public sealed record ReviewNewsItem(Guid ReviewId, ReviewSubjectType SubjectType, Guid SubjectId, string SubjectName, int Rating, DateTimeOffset At);

/// <param name="Received">Reviews of the user's own public profiles that they have not answered, newest first.</param>
/// <param name="Answers">Answers to reviews that the user wrote, newest first.</param>
public sealed record ReviewNews(IReadOnlyList<ReviewNewsItem> Received, IReadOnlyList<ReviewNewsItem> Answers);

public interface IReviewNewsQuery
{
    /// <summary>Only what is on a public page, because that is where the news leads.</summary>
    public Task<ReviewNews> ListAsync(Guid userId, DateTimeOffset since, int take, CancellationToken cancellationToken = default);
}

/// <summary>What the bell on the account page tells about reviews.</summary>
public sealed class ListReviewNewsUseCase(IReviewNewsQuery query, TimeProvider timeProvider)
{
    public const int Days = 30;
    public const int MaximumOfEach = 10;

    public Task<ReviewNews> ExecuteAsync(Guid userId, CancellationToken cancellationToken = default) =>
        query.ListAsync(userId, timeProvider.GetUtcNow().AddDays(-Days), MaximumOfEach, cancellationToken);
}
