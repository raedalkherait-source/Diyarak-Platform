using Xunit;

namespace Diyarak.Market.Property.Tests;

public sealed class PlaceNameTests
{
    [Theory]
    [InlineData("المزة", "المزه")]
    [InlineData("المزة", "مزة")]
    [InlineData("المزة", "حي المَزّة")]
    [InlineData("المزة", "  المــزة. ")]
    [InlineData("كفر سوسة", "كفرسوسه")]
    [InlineData("دير الزور", "ديرالزور")]
    [InlineData("أبو رمانة", "ابو رمانه")]
    [InlineData("المزة 86", "مزة٨٦")]
    [InlineData("مشروع دمر", "مشروع-دمّر")]
    [InlineData("مصطفى", "مصطفي")]
    [InlineData("Mezzeh", "MEZZEH")]
    public void Spellings_of_one_place_have_one_key(string first, string second) =>
        Assert.Equal(PlaceName.Key(first), PlaceName.Key(second));

    [Theory]
    [InlineData("حلب", "الحلبوني")]
    [InlineData("المزة", "المزرعة")]
    [InlineData("المزة", "المزة فيلات")]
    [InlineData("برزة", "برزة البلد")]
    public void Different_places_have_different_keys(string first, string second) =>
        Assert.NotEqual(PlaceName.Key(first), PlaceName.Key(second));

    [Fact]
    public void A_property_is_found_by_each_word_and_by_words_written_together()
    {
        Assert.Equal(
            Sorted("مزه", "فيلات", "غربيه", "مزهفيلات", "فيلاتغربيه", "مزهفيلاتغربيه", "دمشق"),
            PlaceName.SearchWords("المزة فيلات غربية", "دمشق"));
        Assert.Equal(["جرمانا"], PlaceName.SearchWords(null, "جرمانا"));
    }

    [Fact]
    public void Searched_words_lose_the_article_and_generic_words()
    {
        Assert.Equal(["مزه", "دمشق"], PlaceName.Words("حي المزة، دمشق"));
        Assert.Equal(["حي"], PlaceName.Words("حي"));
        Assert.Equal(["ال"], PlaceName.Words("ال"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" -- %_ ")]
    public void A_name_without_letters_has_no_words(string? name)
    {
        Assert.Empty(PlaceName.Words(name));
        Assert.Empty(PlaceName.Key(name));
        Assert.Empty(PlaceName.SearchWords(name));
    }

    private static string[] Sorted(params string[] words) => [.. words.Order(StringComparer.Ordinal)];
}
