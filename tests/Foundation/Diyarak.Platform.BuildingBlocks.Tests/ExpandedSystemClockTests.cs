namespace Diyarak.Platform.BuildingBlocks.Tests;

public sealed class ExpandedSystemClockTests
{
    [Fact]
    public void Instance_is_singleton()
    {
        Assert.Same(SystemClock.Instance, SystemClock.Instance);
    }

    [Fact]
    public void UtcNow_returns_current_time()
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;
        DateTimeOffset result = SystemClock.Instance.UtcNow;
        DateTimeOffset after = DateTimeOffset.UtcNow;
        Assert.InRange(result, before, after);
    }

    [Fact]
    public void UtcNow_offset_is_zero()
    {
        Assert.Equal(TimeSpan.Zero, SystemClock.Instance.UtcNow.Offset);
    }

    [Fact]
    public void Implements_IClock()
    {
        Assert.IsAssignableFrom<IClock>(SystemClock.Instance);
        Assert.True(SystemClock.Instance.UtcNow <= DateTimeOffset.UtcNow);
    }

    [Fact]
    public void ErrorType_enum_values()
    {
        Assert.Equal(0, (int)ErrorType.None);
        Assert.Equal(1, (int)ErrorType.Validation);
        Assert.Equal(2, (int)ErrorType.NotFound);
        Assert.Equal(3, (int)ErrorType.Conflict);
        Assert.Equal(4, (int)ErrorType.Unauthorized);
        Assert.Equal(5, (int)ErrorType.Forbidden);
        Assert.Equal(6, (int)ErrorType.Failure);
    }

    [Fact]
    public void ErrorType_has_7_members()
    {
        Assert.Equal(7, Enum.GetValues<ErrorType>().Length);
    }

    [Fact]
    public void Error_None_is_singleton()
    {
        Assert.Same(Error.None, Error.None);
    }

    [Fact]
    public void Result_success_has_no_error()
    {
        Result result = Result.Success();
        Assert.True(result.IsSuccess);
        Assert.False(result.IsFailure);
        Assert.Equal(Error.None, result.Error);
    }

    [Fact]
    public void Result_failure_has_error()
    {
        Error error = Error.Validation("test", "desc");
        Result result = Result.Failure(error);
        Assert.False(result.IsSuccess);
        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public void Result_generic_success_has_value()
    {
        Result<int> result = Result.Success(42);
        Assert.True(result.IsSuccess);
        Assert.Equal(42, result.Value);
    }

    [Fact]
    public void Result_generic_failure_throws_on_value_access()
    {
        Result<int> result = Result.Failure<int>(Error.NotFound("x", "y"));
        Assert.False(result.IsSuccess);
        Assert.Throws<InvalidOperationException>(() => result.Value);
    }

    [Fact]
    public void Result_success_rejects_non_none_error()
    {
        Assert.Throws<ArgumentException>(() =>
            Result.Failure(Error.None));
    }
}
