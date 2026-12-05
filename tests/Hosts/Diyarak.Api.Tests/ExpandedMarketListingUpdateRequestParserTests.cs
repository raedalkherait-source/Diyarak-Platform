using System.Text.Json;
using Diyarak.Api.Market;
using Xunit;

namespace Diyarak.Api.Tests;

public sealed class ExpandedMarketListingUpdateRequestParserTests
{
    private static JsonElement Parse(string json) =>
        JsonDocument.Parse(json).RootElement;

    [Fact]
    public void Rejects_negative_version()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":-1}"""), out _));
    }

    [Fact]
    public void String_version_throws()
    {
        Assert.ThrowsAny<Exception>(() =>
            MarketListingUpdateRequestParser.TryParse(
                Parse("""{"version":"1"}"""), out _));
    }

    [Fact]
    public void Full_patch_with_all_fields()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""
            {
              "version": 5,
              "context": { "publishingRole": "ProfessionalOrAgent", "transactionIntent": "Sell" },
              "headline": "شقة للبيع",
              "price": { "isOnRequest": false, "amount": 25000000, "currency": "SYP" },
              "availableFromDate": "2026-01-15",
              "contact": { "allowCalls": true, "allowWhatsApp": true }
            }
            """), out var patch);

        Assert.True(ok);
        Assert.Equal(5, patch.ExpectedVersion);
        Assert.True(patch.UpdateContext);
        Assert.True(patch.UpdateHeadline);
        Assert.Equal("شقة للبيع", patch.Headline!.Value);
        Assert.True(patch.UpdatePrice);
        Assert.False(patch.Price!.IsOnRequest);
        Assert.Equal(25000000m, patch.Price.Amount!.Value.Amount);
        Assert.True(patch.UpdateAvailableFromDate);
        Assert.Equal(new DateOnly(2026, 1, 15), patch.AvailableFromDate!.Value);
        Assert.True(patch.UpdateContact);
        Assert.True(patch.Contact!.AllowCalls);
        Assert.True(patch.Contact.AllowWhatsApp);
    }

    [Fact]
    public void Rejects_whitespace_headline()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"headline":"   "}"""), out _));
    }

    [Fact]
    public void Rejects_non_string_headline()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"headline":42}"""), out _));
    }

    [Fact]
    public void Rejects_empty_headline()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"headline":""}"""), out _));
    }

    [Fact]
    public void Rejects_non_object_context()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"context":"Owner"}"""), out _));
    }

    [Fact]
    public void Rejects_context_missing_transaction_intent()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"context":{"publishingRole":"Owner"}}"""), out _));
    }

    [Fact]
    public void Rejects_context_missing_publishing_role()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"context":{"transactionIntent":"Sell"}}"""), out _));
    }

    [Fact]
    public void Rejects_negative_price_amount()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":false,"amount":-100,"currency":"USD"}}"""), out _));
    }

    [Fact]
    public void Rejects_known_price_missing_currency()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":false,"amount":100}}"""), out _));
    }

    [Fact]
    public void Rejects_known_price_missing_amount()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":false,"currency":"USD"}}"""), out _));
    }

    [Fact]
    public void Rejects_non_object_price()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":50000}"""), out _));
    }

    [Fact]
    public void Rejects_price_missing_isOnRequest()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"amount":100,"currency":"USD"}}"""), out _));
    }

    [Fact]
    public void Accepts_zero_price_amount()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":false,"amount":0,"currency":"SYP"}}"""), out var patch);

        Assert.True(ok);
        Assert.Equal(0m, patch.Price!.Amount!.Value.Amount);
    }

    [Fact]
    public void Rejects_invalid_currency_code()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"price":{"isOnRequest":false,"amount":100,"currency":"INVALID"}}"""), out _));
    }

    [Fact]
    public void Rejects_non_string_date()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"availableFromDate":20250615}"""), out _));
    }

    [Fact]
    public void Rejects_contact_missing_allowWhatsApp()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"contact":{"allowCalls":true}}"""), out _));
    }

    [Fact]
    public void Rejects_contact_missing_allowCalls()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"contact":{"allowWhatsApp":true}}"""), out _));
    }

    [Fact]
    public void Rejects_non_object_contact()
    {
        Assert.False(MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"contact":"calls"}"""), out _));
    }

    [Fact]
    public void Context_enums_are_case_insensitive()
    {
        bool ok = MarketListingUpdateRequestParser.TryParse(
            Parse("""{"version":1,"context":{"publishingRole":"owner","transactionIntent":"sell"}}"""), out var patch);

        Assert.True(ok);
        Assert.True(patch.UpdateContext);
    }
}
