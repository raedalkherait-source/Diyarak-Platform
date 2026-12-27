using System.Text.RegularExpressions;
using Diyarak.Platform.SharedKernel;

namespace Diyarak.Market.Listing;

/// <summary>What the publisher says about the property in their own words, in paragraphs (ADR-0218).</summary>
public sealed partial class ListingDescription : ValueObject
{
    public const int MaximumLength = 3000;

    public ListingDescription(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        string tidy = Tidy(value);
        if (tidy.Length > MaximumLength)
            throw new ArgumentException($"Description exceeds {MaximumLength} characters.", nameof(value));

        Value = tidy;
    }

    public string Value { get; }

    /// <summary>The text with one kind of line break, and no more than one empty line in a row.</summary>
    public static string Tidy(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return EmptyLines().Replace(text.ReplaceLineEndings("\n").Trim(), "\n\n");
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;

    [GeneratedRegex(@"\n[^\S\n]*\n\s*\n", RegexOptions.CultureInvariant)]
    private static partial Regex EmptyLines();
}
