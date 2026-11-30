namespace Diyarak.Platform.BuildingBlocks.Tests;

public sealed class ExpandedResultTests
{
    [Fact]
    public void Success_IsFailure_is_false()
    {
        Result result = Result.Success();

        Assert.False(result.IsFailure);
    }

    [Fact]
    public void Failure_IsSuccess_is_false()
    {
        Result result = Result.Failure(Error.Validation("code", "desc"));

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void Success_with_error_throws()
    {
        Assert.Throws<ArgumentException>(
            () => new TestableResult(true, Error.Validation("x", "y")));
    }

    [Fact]
    public void Failure_with_no_error_throws()
    {
        Assert.Throws<ArgumentException>(
            () => new TestableResult(false, Error.None));
    }

    [Fact]
    public void Null_error_throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new TestableResult(true, null!));
    }

    [Fact]
    public void Generic_success_IsFailure_is_false()
    {
        Result<string> result = Result.Success("hello");

        Assert.False(result.IsFailure);
        Assert.Equal("hello", result.Value);
    }

    [Fact]
    public void Generic_failure_IsSuccess_is_false()
    {
        Result<string> result = Result.Failure<string>(Error.NotFound("x", "y"));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
    }

    [Fact]
    public void Generic_failure_error_is_preserved()
    {
        Error error = Error.Conflict("dup", "already exists");
        Result<int> result = Result.Failure<int>(error);

        Assert.Equal(error, result.Error);
    }

    private sealed class TestableResult : Result
    {
        public TestableResult(bool isSuccess, Error error) : base(isSuccess, error) { }
    }
}
