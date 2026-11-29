namespace Diyarak.Platform.Contracts.Tests;

public sealed class ExpandedContractTests
{
    [Fact]
    public void Failure_rejects_null_problem()
    {
        Assert.Throws<ArgumentNullException>(() => ApiResponse.Failure<int>(null!));
    }

    [Fact]
    public void Success_response_has_null_problem()
    {
        ApiResponse<string> response = ApiResponse.Success("hello");
        Assert.Null(response.Problem);
        Assert.True(response.IsSuccess);
    }

    [Fact]
    public void Failure_response_has_default_data()
    {
        ApiResponse<int> response = ApiResponse.Failure<int>(new ProblemContract("err", "Error"));
        Assert.Equal(0, response.Data);
        Assert.False(response.IsSuccess);
    }

    [Fact]
    public void Success_without_correlation_id()
    {
        ApiResponse<int> response = ApiResponse.Success(42);
        Assert.Null(response.CorrelationId);
    }

    [Fact]
    public void PagedResponse_preserves_all_fields()
    {
        var items = new[] { "a", "b" };
        var response = new PagedResponse<string>(items, 2, 10, 25, 3);
        Assert.Equal(items, response.Items);
        Assert.Equal(2, response.PageNumber);
        Assert.Equal(10, response.PageSize);
        Assert.Equal(25, response.TotalCount);
        Assert.Equal(3, response.TotalPages);
    }

    [Fact]
    public void FilterContract_preserves_fields()
    {
        var filter = new FilterContract("price", "gte", "100000");
        Assert.Equal("price", filter.Field);
        Assert.Equal("gte", filter.Operator);
        Assert.Equal("100000", filter.Value);
    }

    [Fact]
    public void FilterContract_allows_null_value()
    {
        var filter = new FilterContract("status", "eq", null);
        Assert.Null(filter.Value);
    }

    [Fact]
    public void ProblemContract_record_equality()
    {
        var a = new ProblemContract("not_found", "Not found");
        var b = new ProblemContract("not_found", "Not found");
        Assert.Equal(a, b);
    }

    [Fact]
    public void SortContract_ascending_direction()
    {
        var sort = new SortContract("name", SortDirection.Ascending);
        Assert.Equal("name", sort.Field);
        Assert.Equal(SortDirection.Ascending, sort.Direction);
    }
}
