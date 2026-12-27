using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Listing;

/// <summary>
/// The words that a listing's headline and description are found by (ADR-0219). Arabic writes "and", "with",
/// "for" and "the" as part of the next word, so والمصعد and بمصعد are found by مصعد too.
/// </summary>
public static class ListingWords
{
    private const int ShortestRest = 3;

    /// <summary>What is stored with the listing.</summary>
    public static string[] Of(params ReadOnlySpan<string?> texts)
    {
        var words = new SortedSet<string>(StringComparer.Ordinal);

        foreach (string? text in texts)
        {
            foreach (string word in Split(text))
            {
                words.Add(Bare(word));

                foreach (string inner in WithoutPrefixes(word))
                    words.Add(Bare(inner));
            }
        }

        return [.. words];
    }

    /// <summary>What somebody searches for. All of them must be among <see cref="Of"/>.</summary>
    public static string[] Searched(string? text) =>
        [.. Split(text).Select(Bare).Distinct(StringComparer.Ordinal)];

    private static string[] Split(string? text) =>
        ArabicText.Simplify(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>The word without "the", and without the ending that tells غرفة from غرف and مفروشة from مفروش.</summary>
    private static string Bare(string word)
    {
        string bare = ArabicText.WithoutArticle(word);
        return bare.Length > ShortestRest && bare[^1] == 'ه' ? bare[..^1] : bare;
    }

    /// <summary>A letter that belongs to the word itself is taken off as well. That only adds a word nobody looks for.</summary>
    private static IEnumerable<string> WithoutPrefixes(string word)
    {
        string rest = word;

        if (rest.Length > ShortestRest && rest[0] is 'و' or 'ف')
        {
            rest = rest[1..];
            yield return rest;
        }

        foreach (string inner in WithoutPreposition(word))
            yield return inner;

        if (rest.Length < word.Length)
        {
            foreach (string inner in WithoutPreposition(rest))
                yield return inner;
        }
    }

    private static IEnumerable<string> WithoutPreposition(string word)
    {
        if (word.Length > ShortestRest && word[0] is 'ب' or 'ك' or 'ل')
            yield return word[1..];

        // "For the" drops a letter: للمصعد.
        if (word.Length > ShortestRest + 1 && word.StartsWith("لل", StringComparison.Ordinal))
            yield return word[2..];
    }
}
