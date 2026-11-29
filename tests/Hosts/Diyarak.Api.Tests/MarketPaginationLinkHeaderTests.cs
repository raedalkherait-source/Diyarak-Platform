using Diyarak.Api.Market;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class MarketPaginationLinkHeaderTests
{
    private static DefaultHttpContext CreateContext() => new();

    [Fact]
    public void Set_adds_next_link_on_first_page_with_more()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/listings", 1, 20, hasMore: true);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("rel=\"next\"", link);
        Assert.DoesNotContain("rel=\"prev\"", link);
        Assert.Contains("page=2", link);
        Assert.Contains("pageSize=20", link);
    }

    [Fact]
    public void Set_adds_prev_link_on_second_page_without_more()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/listings", 2, 20, hasMore: false);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("rel=\"prev\"", link);
        Assert.DoesNotContain("rel=\"next\"", link);
        Assert.Contains("page=1", link);
    }

    [Fact]
    public void Set_adds_both_links_on_middle_page()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/listings", 3, 10, hasMore: true);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("rel=\"prev\"", link);
        Assert.Contains("rel=\"next\"", link);
        Assert.Contains("page=2", link);
        Assert.Contains("page=4", link);
    }

    [Fact]
    public void Set_no_link_on_first_page_without_more()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/listings", 1, 20, hasMore: false);

        Assert.False(context.Response.Headers.ContainsKey("Link"));
    }

    [Fact]
    public void Set_preserves_query_parameters()
    {
        var context = CreateContext();
        context.Request.QueryString = new QueryString("?category=Apartment&page=1&pageSize=20");

        MarketPaginationLinkHeader.Set(
            context.Response, "/listings", 1, 20, hasMore: true,
            preservedQuery: context.Request.Query);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("category=Apartment", link);
        Assert.Contains("page=2", link);
        Assert.Contains("pageSize=20", link);
    }

    [Fact]
    public void Set_excludes_page_and_pageSize_from_preserved_query()
    {
        var context = CreateContext();
        context.Request.QueryString = new QueryString("?page=5&pageSize=50&sort=newest");

        MarketPaginationLinkHeader.Set(
            context.Response, "/listings", 2, 20, hasMore: true,
            preservedQuery: context.Request.Query);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("sort=newest", link);
        Assert.DoesNotContain("page=5", link);
        Assert.DoesNotContain("pageSize=50", link);
    }

    [Fact]
    public void Set_rejects_zero_page()
    {
        var context = CreateContext();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MarketPaginationLinkHeader.Set(context.Response, "/listings", 0, 20, hasMore: false));
    }

    [Fact]
    public void Set_rejects_zero_page_size()
    {
        var context = CreateContext();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MarketPaginationLinkHeader.Set(context.Response, "/listings", 1, 0, hasMore: false));
    }

    [Fact]
    public void Set_rejects_null_collection_path()
    {
        var context = CreateContext();
        Assert.ThrowsAny<ArgumentException>(() =>
            MarketPaginationLinkHeader.Set(context.Response, null!, 1, 20, hasMore: false));
    }
}
