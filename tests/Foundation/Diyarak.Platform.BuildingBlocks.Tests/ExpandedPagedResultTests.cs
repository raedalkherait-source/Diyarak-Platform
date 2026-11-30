namespace Diyarak.Platform.BuildingBlocks.Tests;

public sealed class ExpandedPagedResultTests
{
    [Fact]
    public void First_page_has_no_previous()
    {
        PagedResult<int> result = new([1, 2], 1, 10, 20);

        Assert.False(result.HasPreviousPage);
        Assert.True(result.HasNextPage);
    }

    [Fact]
    public void Last_page_has_no_next()
    {
        PagedResult<int> result = new([1, 2], 2, 10, 20);

        Assert.True(result.HasPreviousPage);
        Assert.False(result.HasNextPage);
    }

    [Fact]
    public void Single_page_has_neither()
    {
        PagedResult<int> result = new([1], 1, 10, 1);

        Assert.False(result.HasPreviousPage);
        Assert.False(result.HasNextPage);
    }

    [Fact]
    public void Null_items_throws()
    {
        Assert.Throws<ArgumentNullException>(
            () => new PagedResult<int>(null!, 1, 10, 0));
    }

    [Fact]
    public void Zero_page_number_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PagedResult<int>([], 0, 10, 0));
    }

    [Fact]
    public void Zero_page_size_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PagedResult<int>([], 1, 0, 0));
    }

    [Fact]
    public void Negative_total_count_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new PagedResult<int>([], 1, 10, -1));
    }

    [Fact]
    public void TotalPages_rounds_up()
    {
        PagedResult<int> result = new([1], 1, 3, 7);

        Assert.Equal(3, result.TotalPages);
    }

    [Fact]
    public void Items_are_materialized()
    {
        int[] source = [10, 20, 30];
        PagedResult<int> result = new(source, 1, 10, 3);

        Assert.Equal(3, result.Items.Count);
        Assert.Contains(20, result.Items);
    }
}
