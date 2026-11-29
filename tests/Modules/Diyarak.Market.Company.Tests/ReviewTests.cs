using Xunit;

namespace Diyarak.Market.Company.Tests;

public sealed class ReviewTests
{
    private static readonly Guid AuthorId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SubjectId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Now = new(2025, 1, 15, 12, 0, 0, TimeSpan.Zero);

    private static Review ValidReview(int rating = 4, string? comment = "ممتاز") =>
        Review.Create(Guid.NewGuid(), AuthorId, SubjectId, ReviewSubjectType.Agency, rating, comment, Now);

    [Fact]
    public void Create_sets_all_fields()
    {
        Review review = ValidReview();

        Assert.Equal(AuthorId, review.AuthorUserId);
        Assert.Equal(SubjectId, review.SubjectId);
        Assert.Equal(ReviewSubjectType.Agency, review.SubjectType);
        Assert.Equal(4, review.Rating);
        Assert.Equal("ممتاز", review.Comment);
        Assert.Equal(Now, review.CreatedAt);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public void Accepts_boundary_ratings(int rating)
    {
        Review review = ValidReview(rating);
        Assert.Equal(rating, review.Rating);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(-1)]
    public void Rejects_out_of_range_ratings(int rating)
    {
        Assert.Throws<ArgumentException>(() => ValidReview(rating));
    }

    [Fact]
    public void Null_comment_is_stored_as_null()
    {
        Review review = ValidReview(comment: null);
        Assert.Null(review.Comment);
    }

    [Fact]
    public void Blank_comment_is_normalized_to_null()
    {
        Review review = ValidReview(comment: "   ");
        Assert.Null(review.Comment);
    }

    [Fact]
    public void Rejects_comment_exceeding_max_length()
    {
        string longComment = new('أ', Review.MaximumCommentLength + 1);
        Assert.Throws<ArgumentException>(() => ValidReview(comment: longComment));
    }

    [Fact]
    public void Rejects_comment_with_control_characters()
    {
        Assert.Throws<ArgumentException>(() => ValidReview(comment: "good\x01review"));
    }

    [Fact]
    public void Allows_newlines_in_comment()
    {
        Review review = ValidReview(comment: "سطر أول\nسطر ثاني");
        Assert.Contains("\n", review.Comment);
    }

    [Fact]
    public void Rejects_empty_author_id()
    {
        Assert.Throws<ArgumentException>(() =>
            Review.Create(Guid.NewGuid(), Guid.Empty, SubjectId, ReviewSubjectType.Agency, 3, null, Now));
    }

    [Fact]
    public void Rejects_empty_subject_id()
    {
        Assert.Throws<ArgumentException>(() =>
            Review.Create(Guid.NewGuid(), AuthorId, Guid.Empty, ReviewSubjectType.Agency, 3, null, Now));
    }

    [Fact]
    public void Rejects_invalid_subject_type()
    {
        Assert.Throws<ArgumentException>(() =>
            Review.Create(Guid.NewGuid(), AuthorId, SubjectId, (ReviewSubjectType)999, 3, null, Now));
    }

    [Fact]
    public void Accepts_contractor_subject_type()
    {
        Review review = Review.Create(Guid.NewGuid(), AuthorId, SubjectId, ReviewSubjectType.Contractor, 5, null, Now);
        Assert.Equal(ReviewSubjectType.Contractor, review.SubjectType);
    }
}
