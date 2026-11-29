using Diyarak.Api.Market;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class PublicMarketListingEntityTagMatchTests
{
    [Fact]
    public void Returns_false_when_no_header()
    {
        var headers = new HeaderDictionary();
        Assert.False(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"abc\""));
    }

    [Fact]
    public void Returns_true_for_exact_match()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "\"ABC123\"" };
        Assert.True(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"ABC123\""));
    }

    [Fact]
    public void Returns_false_for_mismatch()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "\"OLD\"" };
        Assert.False(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"NEW\""));
    }

    [Fact]
    public void Returns_true_for_wildcard()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "*" };
        Assert.True(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"anything\""));
    }

    [Fact]
    public void Returns_true_for_weak_prefix_match()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "W/\"ABC123\"" };
        Assert.True(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"ABC123\""));
    }

    [Fact]
    public void Returns_true_when_match_in_comma_separated_list()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "\"AAA\", \"BBB\", \"CCC\"" };
        Assert.True(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"BBB\""));
    }

    [Fact]
    public void Returns_false_for_empty_header_value()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "" };
        Assert.False(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"tag\""));
    }

    [Fact]
    public void Match_is_case_sensitive()
    {
        var headers = new HeaderDictionary { ["If-None-Match"] = "\"abc\"" };
        Assert.False(PublicMarketListingEntityTag.MatchesIfNoneMatch(headers, "\"ABC\""));
    }
}
