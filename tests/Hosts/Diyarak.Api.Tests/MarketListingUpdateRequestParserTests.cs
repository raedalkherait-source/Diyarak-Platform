using System.Text.Json;
using Diyarak.Api.Market;
using Diyarak.Market.Application;
using Diyarak.Market.Listing;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class MarketListingUpdateRequestParserTests
{
    private static JsonElement Parse(string json) =>
        JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Parses_minimal_patch_with_only_version()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":3}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.Equal(3, patch.ExpectedVersion);
        Assert.False(patch.UpdateContext);
        Assert.False(patch.UpdateHeadline);
        Assert.False(patch.UpdatePrice);
        Assert.False(patch.UpdateAvailableFromDate);
        Assert.False(patch.UpdateContact);
    }

    [Fact]
    public void Parses_headline_update()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"headline":"شقة فاخرة"}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.True(patch.UpdateHeadline);
        Assert.Equal("شقة فاخرة", patch.Headline!.Value);
    }

    [Theory]
    [InlineData("\"  مع مصعد\\r\\nوشرفة \"", "مع مصعد\nوشرفة")]
    [InlineData("\" \\n \"", null)]
    [InlineData("null", null)]
    public void Parses_description_update(string json, string? expected)
    {
        Assert.True(MarketListingUpdateRequestParser.TryParse(
            Parse($$"""{"version":1,"description":{{json}}}"""), out UpdateListingPatch patch));

        Assert.True(patch.UpdateDescription);
        Assert.True(patch.HasChanges);
        Assert.Equal(expected, patch.Description?.Value);
    }

    [Fact]
    public void Refuses_a_description_that_is_no_text_or_too_long()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(Parse("""{"version":1,"description":5}"""), out _));
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse($$"""{"version":1,"description":"{{new string('a', 3001)}}"}"""), out _));
    }

    [Theory]
    [InlineData("""{"isOnRequest":false,"amount":300,"currency":"USD","rentPeriod":"Year"}""", true, RentPeriod.Year)]
    [InlineData("""{"isOnRequest":false,"amount":300,"currency":"USD","rentPeriod":null}""", true, null)]
    [InlineData("""{"isOnRequest":false,"amount":300,"currency":"USD","rentPeriod":"Week"}""", false, null)]
    [InlineData("""{"isOnRequest":false,"amount":300,"currency":"USD","rentPeriod":2}""", false, null)]
    [InlineData("""{"isOnRequest":true,"rentPeriod":"Month"}""", false, null)]
    public void Parses_the_period_of_a_rent(string price, bool valid, RentPeriod? expected)
    {
        Assert.Equal(valid, MarketListingUpdateRequestParser.TryParse(Parse($$"""{"version":1,"price":{{price}}}"""), out UpdateListingPatch patch));
        if (valid)
            Assert.Equal(expected, patch.Price!.RentPeriod);
    }

    [Theory]
    [InlineData("""{"isOnRequest":false,"amount":300,"currency":"USD","isNegotiable":true}""", true, true)]
    [InlineData("""{"isOnRequest":false,"amount":300,"currency":"USD"}""", true, false)]
    [InlineData("""{"isOnRequest":true,"isNegotiable":false}""", true, false)]
    [InlineData("""{"isOnRequest":true,"isNegotiable":true}""", false, false)]
    [InlineData("""{"isOnRequest":false,"amount":300,"currency":"USD","isNegotiable":"yes"}""", false, false)]
    public void Parses_whether_a_price_is_negotiable(string price, bool valid, bool expected)
    {
        Assert.Equal(valid, MarketListingUpdateRequestParser.TryParse(Parse($$"""{"version":1,"price":{{price}}}"""), out UpdateListingPatch patch));
        if (valid)
            Assert.Equal(expected, patch.Price!.IsNegotiable);
    }

    [Fact]
    public void Parses_on_request_price()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":true}}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.True(patch.UpdatePrice);
        Assert.True(patch.Price!.IsOnRequest);
    }

    [Fact]
    public void Parses_known_price()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":false,"amount":50000,"currency":"SYP"}}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.False(patch.Price!.IsOnRequest);
        Assert.Equal(50000m, patch.Price.Amount!.Value.Amount);
    }

    [Fact]
    public void Rejects_on_request_price_with_amount()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":true,"amount":100,"currency":"USD"}}"""), out _);

        Assert.False(ok);
    }

    [Fact]
    public void Parses_context_update()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"context":{"publishingRole":"Owner","transactionIntent":"Rent"}}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.True(patch.UpdateContext);
    }

    [Fact]
    public void Rejects_invalid_publishing_role()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"context":{"publishingRole":"Invalid","transactionIntent":"Rent"}}"""), out _);

        Assert.False(ok);
    }

    [Fact]
    public void Parses_null_available_from_date()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"availableFromDate":null}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.True(patch.UpdateAvailableFromDate);
        Assert.Null(patch.AvailableFromDate);
    }

    [Fact]
    public void Parses_valid_available_from_date()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"availableFromDate":"2025-06-15"}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.Equal(new DateOnly(2025, 6, 15), patch.AvailableFromDate!.Value);
    }

    [Fact]
    public void Rejects_invalid_date_format()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"availableFromDate":"15/06/2025"}"""), out _);

        Assert.False(ok);
    }

    [Fact]
    public void Parses_contact_update()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"contact":{"allowCalls":true,"allowWhatsApp":false}}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.True(patch.UpdateContact);
        Assert.True(patch.Contact!.AllowCalls);
        Assert.False(patch.Contact.AllowWhatsApp);
    }

    [Fact]
    public void Parses_null_contact_to_clear()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"contact":null}"""), out UpdateListingPatch patch);

        Assert.True(ok);
        Assert.True(patch.UpdateContact);
        Assert.Null(patch.Contact);
    }

    [Fact]
    public void Rejects_contact_with_no_channels()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"contact":{"allowCalls":false,"allowWhatsApp":false}}"""), out _);

        Assert.False(ok);
    }

    [Fact]
    public void Rejects_missing_version()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"headline":"test"}"""), out _);

        Assert.False(ok);
    }

    [Fact]
    public void Rejects_zero_version()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":0}"""), out _);

        Assert.False(ok);
    }

    [Fact]
    public void Rejects_non_object_root()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""42"""), out _);

        Assert.False(ok);
    }

    [Theory]
    [InlineData("""{"version":"3"}""")]
    [InlineData("""{"version":null}""")]
    [InlineData("""{"version":3,"price":{"isOnRequest":false,"amount":"5000","currency":"USD"}}""")]
    public void Rejects_text_in_place_of_a_number(string json)
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(Parse(json), out _);

        Assert.False(ok);
    }
}
