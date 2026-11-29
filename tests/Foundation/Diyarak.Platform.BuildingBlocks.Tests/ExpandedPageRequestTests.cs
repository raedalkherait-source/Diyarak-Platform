namespace Diyarak.Platform.BuildingBlocks.Tests;

public sealed class ExpandedPageRequestTests
{
    [Theory]
    [InlineData(1, 20, 0)]
    [InlineData(2, 20, 20)]
    [InlineData(3, 10, 20)]
    [InlineData(5, 50, 200)]
    public void Skip_calculates_correctly(int page, int size, int expectedSkip)
    {
        Assert.Equal(expectedSkip, new PageRequest(page, size).Skip);
    }

    [Fact]
    public void Defaults_are_page_1_size_20()
    {
        var request = new PageRequest();
        Assert.Equal(1, request.PageNumber);
        Assert.Equal(20, request.PageSize);
    }

    [Fact]
    public void MaximumPageSize_is_200()
    {
        Assert.Equal(200, PageRequest.MaximumPageSize);
    }

    [Fact]
    public void Accepts_maximum_page_size()
    {
        var request = new PageRequest(1, 200);
        Assert.Equal(200, request.PageSize);
    }

    [Fact]
    public void Rejects_negative_page()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRequest(-1, 20));
    }

    [Fact]
    public void Rejects_negative_page_size()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageRequest(1, -1));
    }
}
