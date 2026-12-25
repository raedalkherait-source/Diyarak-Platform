using System.Globalization;
using System.Text;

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
            .. Simplify(name)
                .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(word => new Word(word, WithoutArticle(word))),
        ];
        List<Word> specific = [.. words.Where(word => !GenericWords.Contains(word.Bare))];
        return specific.Count > 0 ? specific : words;
    }

    private static string WithoutArticle(string word) =>
        word.Length >= 4 && word.StartsWith("ال", StringComparison.Ordinal) ? word[2..] : word;

    /// <summary>Letters that are often mixed up become one, vowel marks go, and anything else separates words.</summary>
    private static string Simplify(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "";

        var simple = new StringBuilder(name.Length);

        foreach (char letter in name.Normalize(NormalizationForm.FormKC))
        {
            switch (letter)
            {
                case 'أ' or 'إ' or 'آ' or 'ٱ':
                    simple.Append('ا');
                    break;
                case 'ة':
                    simple.Append('ه');
                    break;
                case 'ى' or 'ئ' or 'ی':
                    simple.Append('ي');
                    break;
                case 'ؤ':
                    simple.Append('و');
                    break;
                case 'ک':
                    simple.Append('ك');
                    break;
                case 'ء' or 'ـ':
                    break;
                default:
                    AppendOther(simple, letter);
                    break;
            }
        }

        return simple.ToString();
    }

    private static void AppendOther(StringBuilder simple, char letter)
    {
        if (CharUnicodeInfo.GetDecimalDigitValue(letter) is >= 0 and int digit)
            simple.Append((char)('0' + digit));
        else if (char.IsLetter(letter))
            simple.Append(char.ToLowerInvariant(letter));
        else if (CharUnicodeInfo.GetUnicodeCategory(letter) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))
            simple.Append(' ');
    }

    private readonly record struct Word(string Written, string Bare);
}
