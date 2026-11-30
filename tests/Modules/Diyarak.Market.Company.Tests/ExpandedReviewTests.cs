using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ExpandedReviewTests
{
    private static readonly Guid AuthorId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SubjectId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Now = new(2025, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static Review ValidReview(int rating = 4, string? comment = "ممتاز") =>
        Review.Create(Guid.NewGuid(), AuthorId, SubjectId, ReviewSubjectType.Agency, rating, comment, Now);

    [Fact]
    public void MinimumRating_is_1() => Assert.Equal(1, Review.MinimumRating);

    [Fact]
    public void MaximumRating_is_5() => Assert.Equal(5, Review.MaximumRating);

    [Fact]
    public void MaximumCommentLength_is_1000() => Assert.Equal(1000, Review.MaximumCommentLength);

    [Fact]
    public void Accepts_comment_at_maximum_length()
    {
        string maxComment = new('ت', Review.MaximumCommentLength);
        Review r = ValidReview(comment: maxComment);
        Assert.Equal(Review.MaximumCommentLength, r.Comment!.Length);
    }

    [Fact]
    public void Empty_comment_is_normalized_to_null()
    {
        Review r = ValidReview(comment: "");
        Assert.Null(r.Comment);
    }

    [Fact]
    public void Allows_carriage_return_in_comment()
    {
        Review r = ValidReview(comment: "سطر\r\nثاني");
        Assert.Contains("\r\n", r.Comment);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Mid_range_ratings_accepted(int rating)
    {
        Review r = ValidReview(rating);
        Assert.Equal(rating, r.Rating);
    }
}
