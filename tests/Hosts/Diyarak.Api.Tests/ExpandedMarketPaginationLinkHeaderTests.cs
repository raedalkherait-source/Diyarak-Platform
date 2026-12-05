using Diyarak.Api.Market;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ExpandedMarketPaginationLinkHeaderTests
{
    private static DefaultHttpContext CreateContext() => new();

    [Fact]
    public void Rejects_null_response()
    {
        Assert.Throws<ArgumentNullException>(() =>
            MarketPaginationLinkHeader.Set(null!, "/listings", 1, 20, hasMore: false));
    }

    [Fact]
    public void Rejects_whitespace_collection_path()
    {
        var context = CreateContext();
        Assert.ThrowsAny<ArgumentException>(() =>
            MarketPaginationLinkHeader.Set(context.Response, "   ", 1, 20, hasMore: false));
    }

    [Fact]
    public void Rejects_negative_page()
    {
        var context = CreateContext();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MarketPaginationLinkHeader.Set(context.Response, "/listings", -1, 20, hasMore: false));
    }

    [Fact]
    public void Rejects_negative_page_size()
    {
        var context = CreateContext();
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            MarketPaginationLinkHeader.Set(context.Response, "/listings", 1, -1, hasMore: false));
    }

    [Fact]
    public void Int_max_page_with_has_more_omits_next()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/listings", int.MaxValue, 20, hasMore: true);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("rel=\"prev\"", link);
        Assert.DoesNotContain("rel=\"next\"", link);
    }

    [Fact]
    public void Link_uses_angle_bracket_format()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/api/listings", 1, 10, hasMore: true);

        string link = context.Response.Headers["Link"].ToString();
        Assert.StartsWith("<", link);
        Assert.Contains(">; rel=\"next\"", link);
    }

    [Fact]
    public void Preserved_query_url_encodes_special_characters()
    {
        var context = CreateContext();
        context.Request.QueryString = new QueryString("?city=%D8%AF%D9%85%D8%B4%D9%82&page=1&pageSize=20");

        MarketPaginationLinkHeader.Set(
            context.Response, "/listings", 1, 20, hasMore: true,
            preservedQuery: context.Request.Query);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("city=", link);
        Assert.DoesNotContain("page=1&", link);
    }

    [Fact]
    public void Preserved_query_excludes_pageSize_case_insensitively()
    {
        var context = CreateContext();
        context.Request.QueryString = new QueryString("?PageSize=50&Page=3&sort=price");

        MarketPaginationLinkHeader.Set(
            context.Response, "/listings", 2, 20, hasMore: true,
            preservedQuery: context.Request.Query);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("sort=price", link);
        Assert.DoesNotContain("PageSize=50", link);
        Assert.DoesNotContain("Page=3", link);
    }

    [Fact]
    public void Null_preserved_query_works()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/listings", 2, 10, hasMore: true, preservedQuery: null);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("rel=\"prev\"", link);
        Assert.Contains("rel=\"next\"", link);
    }

    [Fact]
    public void Page_1_large_page_size()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/listings", 1, 100, hasMore: true);

        string link = context.Response.Headers["Link"].ToString();
        Assert.Contains("pageSize=100", link);
        Assert.Contains("page=2", link);
    }

    [Fact]
    public void Both_links_contain_collection_path()
    {
        var context = CreateContext();
        MarketPaginationLinkHeader.Set(context.Response, "/api/v1/listings", 3, 20, hasMore: true);

        string link = context.Response.Headers["Link"].ToString();
        int count = 0;
        int idx = 0;
        while ((idx = link.IndexOf("/api/v1/listings", idx, System.StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx++;
        }
        Assert.Equal(2, count);
    }
}
