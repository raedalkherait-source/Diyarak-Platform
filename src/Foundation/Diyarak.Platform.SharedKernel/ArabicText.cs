using System.Globalization;
using System.Text;

namespace Diyarak.Platform.SharedKernel;

/// <summary>Makes the spellings of a word alike, so that a search finds it however it was typed (ADR-0126).</summary>
public static class ArabicText
{
    public static string WithoutArticle(string word) =>
        word.Length >= 4 && word.StartsWith("ال", StringComparison.Ordinal) ? word[2..] : word;

    /// <summary>Letters that are often mixed up become one, vowel marks go, and anything else separates words.</summary>
    public static string Simplify(string? name)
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
}
