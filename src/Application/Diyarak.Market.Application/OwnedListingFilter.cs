using Diyarak.Market.Listing;
using Diyarak.Market.Property;
using MarketListing = Diyarak.Market.Listing.Listing;

namespace Diyarak.Market.Application;

/// <summary>Which of their listings an owner asks for (ADR-0129): all by default.</summary>
/// <param name="Status">Only listings with this status.</param>
/// <param name="Text">Only listings whose headline, district or city contains all of these words, in any spelling.</param>
/// <param name="AwaitingConfirmation">Only listings that wait for the owner to say that they are still available (ADR-0163).</param>
public sealed record OwnedListingFilter(ListingStatus? Status = null, string? Text = null, bool AwaitingConfirmation = false)
{
    private readonly string[] _words = PlaceName.Words(Text);

    public bool HasText => _words.Length > 0;

    public bool MatchesStatus(ListingStatus status) => Status is not { } wanted || status == wanted;

    public bool MatchesText(string? headline, IEnumerable<string>? placeWords)
    {
        if (!HasText)
            return true;

        string text = string.Join(' ', [.. PlaceName.SearchWords(headline), .. placeWords ?? []]);
        return Array.TrueForAll(_words, word => text.Contains(word, StringComparison.Ordinal));
    }
}

/// <summary>
/// Some of the listings that match, how many match, and how many the owner has of each status:
/// StatusCounts whatever the filter, FoundCounts those that the text finds (ADR-0135).
/// AwaitingConfirmation counts those that the text finds and that wait for the owner to confirm them.
/// </summary>
public sealed record OwnedListingSlice(
    IReadOnlyList<MarketListing> Items,
    int Total,
    IReadOnlyDictionary<ListingStatus, int> StatusCounts,
    IReadOnlyDictionary<ListingStatus, int> FoundCounts,
    int AwaitingConfirmation = 0);
