using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>
/// Reads a number the way people type it, by the same rules as the portal's lib/typedNumber.ts
/// (ADR-0127): a separator before exactly three digits separates thousands.
/// </summary>
public static partial class TypedNumber
{
    private const int MaximumLength = 40;

    [GeneratedRegex(@"^([1-9][0-9]{0,2})([ ,.'])([0-9]{3}(?:\2[0-9]{3})*)(?:(?!\2)[,.:]([0-9]+))?$", RegexOptions.CultureInvariant)]
    private static partial Regex Grouped();

    [GeneratedRegex("^([0-9]+)(?:[,.:]([0-9]+))?$", RegexOptions.CultureInvariant)]
    private static partial Regex Plain();

    /// <summary>The number, or null when the text is not a number of zero or more.</summary>
    public static decimal? Read(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumLength)
            return null;

        string simple = Simplify(text);
        Match match = Grouped().Match(simple);
        string whole;
        string decimals;

        if (match.Success)
        {
            whole = match.Groups[1].Value + string.Concat(match.Groups[3].Value.Where(char.IsAsciiDigit));
            decimals = match.Groups[4].Value;
        }
        else
        {
            match = Plain().Match(simple);
            if (!match.Success)
                return null;
            whole = match.Groups[1].Value;
            decimals = match.Groups[2].Value;
        }

        string number = decimals.Length > 0 ? $"{whole}.{decimals}" : whole;
        return decimal.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value)
            ? value
            : null;
    }

    private static string Simplify(string text)
    {
        var simple = new StringBuilder(text.Length);

        foreach (char character in text)
        {
            if (CharUnicodeInfo.GetDecimalDigitValue(character) is >= 0 and int digit)
                simple.Append((char)('0' + digit));
            else if (character is '٬' or '،')
                simple.Append(',');
            else if (character is '٫')
                simple.Append(':');
            else if (char.IsWhiteSpace(character))
                simple.Append(' ');
            else if (CharUnicodeInfo.GetUnicodeCategory(character) is not UnicodeCategory.Format)
                simple.Append(character);
        }

        return simple.ToString().Trim();
    }
}
