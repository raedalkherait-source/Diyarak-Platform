using Xunit;

namespace Diyarak.Market.Listing.Tests;

public sealed class ListingWordsTests
{
    [Theory]
    [InlineData("مصعد", "بناء حديث والمصعد جديد")]
    [InlineData("المصعد", "شقة مع مصعد.")]
    [InlineData("مصعد", "شقة بمصعد")]
    [InlineData("مصعد", "مدخل للمصعد")]
    [InlineData("المِصعد", "وبالمصعد كرسي")]
    [InlineData("إطلالة", "شقه باطلاله على البحر")]
    [InlineData("مفروش", "شقة مفروشة")]
    [InlineData("مفروشة", "بيت مفروش")]
    [InlineData("غرفة", "3 غرف")]
    [InlineData("بيع", "شقة للبيع")]
    [InlineData("للبيع", "شقة للبيع")]
    [InlineData("مصعد شرفة", "شرفة واسعة، ومصعد")]
    [InlineData("WIFI ١٢٠", "wifi مجاني، 120 متر")]
    public void A_word_is_found_in_the_forms_that_it_takes_in_a_sentence(string searched, string text)
    {
        string[] stored = ListingWords.Of("عنوان", text);
        Assert.All(ListingWords.Searched(searched), word => Assert.Contains(word, stored));
    }

    [Theory]
    [InlineData("مصعد", "مصاعد")]
    [InlineData("صعد", "مصعد")]
    [InlineData("بحر", "بحري")]
    public void Another_word_is_not(string searched, string text) =>
        Assert.DoesNotContain(Assert.Single(ListingWords.Searched(searched)), ListingWords.Of(text));

    [Theory]
    [InlineData(null)]
    [InlineData(" !؟ 😀 ")]
    public void A_text_without_words_has_none(string? text)
    {
        Assert.Empty(ListingWords.Searched(text));
        Assert.Empty(ListingWords.Of(text));
    }
}
