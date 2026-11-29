namespace Diyarak.Platform.BuildingBlocks.Tests;

public sealed class ErrorTests
{
    [Fact]
    public void None_has_empty_code_and_description()
    {
        Assert.Equal(string.Empty, Error.None.Code);
        Assert.Equal(string.Empty, Error.None.Description);
        Assert.Equal(ErrorType.None, Error.None.Type);
    }

    [Fact]
    public void Validation_factory_sets_type()
    {
        Error error = Error.Validation("field.invalid", "Field is invalid");
        Assert.Equal("field.invalid", error.Code);
        Assert.Equal("Field is invalid", error.Description);
        Assert.Equal(ErrorType.Validation, error.Type);
    }

    [Fact]
    public void NotFound_factory_sets_type()
    {
        Error error = Error.NotFound("entity.missing", "Not found");
        Assert.Equal(ErrorType.NotFound, error.Type);
    }

    [Fact]
    public void Conflict_factory_sets_type()
    {
        Error error = Error.Conflict("duplicate", "Already exists");
        Assert.Equal(ErrorType.Conflict, error.Type);
    }

    [Fact]
    public void Failure_factory_sets_type()
    {
        Error error = Error.Failure("server.error", "Something failed");
        Assert.Equal(ErrorType.Failure, error.Type);
    }

    [Fact]
    public void Record_equality_same_values()
    {
        Error a = Error.Validation("x", "y");
        Error b = Error.Validation("x", "y");
        Assert.Equal(a, b);
    }

    [Fact]
    public void Record_inequality_different_code()
    {
        Assert.NotEqual(Error.Validation("a", "y"), Error.Validation("b", "y"));
    }

    [Fact]
    public void Record_inequality_different_type()
    {
        Assert.NotEqual(
            new Error("x", "y", ErrorType.Validation),
            new Error("x", "y", ErrorType.NotFound));
    }
}
