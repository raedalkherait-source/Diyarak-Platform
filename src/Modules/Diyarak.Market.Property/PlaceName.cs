using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Property;

/// <summary>
/// Compares names of districts and cities the way people write them (ADR-0126): المزة, المزه, مزة
/// and حي المَزّة are one place, and so are كفر سوسة and كفرسوسة.
/// </summary>
public static class PlaceName
{
    /// <summary>Words that say what the place is, not which one.</summary>
    private static readonly HashSet<string> GenericWords = new(StringComparer.Ordinal) { "حي", "منطقه" };

    /// <summary>
    /// The words a property is found by. Words that stand next to each other are also kept as one
    /// word, because many names are written both ways.
    /// </summary>
    public static string[] SearchWords(params ReadOnlySpan<string?> names)
    {
        var words = new SortedSet<string>(StringComparer.Ordinal);

        foreach (string? name in names)
        {
            List<Word> parts = Split(name);

            for (int i = 0; i < parts.Count; i++)
            {
                words.Add(parts[i].Bare);
                if (i + 1 < parts.Count)
                    words.Add(parts[i].Bare + parts[i + 1].Written);
            }

            if (parts.Count > 0)
                words.Add(Join(parts));
        }

        return [.. words];
    }

    /// <summary>The words somebody searches for. All of them must be among <see cref="SearchWords"/>.</summary>
    public static string[] Words(string? name) =>
        [.. Split(name).Select(word => word.Bare).Distinct(StringComparer.Ordinal)];

    /// <summary>The whole name as one word, equal for all spellings of it; empty when it has no letter or digit.</summary>
    public static string Key(string? name) => Join(Split(name));

    private static string Join(List<Word> words) =>
        string.Concat(words.Select((word, i) => i == 0 ? word.Bare : word.Written));

    private static List<Word> Split(string? name)
    {
        List<Word> words =
        [
            .. ArabicText.Simplify(name)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => new Word(word, ArabicText.WithoutArticle(word))),
        ];
        List<Word> specific = [.. words.Where(word => !GenericWords.Contains(word.Bare))];
        return specific.Count > 0 ? specific : words;
    }

    private readonly record struct Word(string Written, string Bare);
}
