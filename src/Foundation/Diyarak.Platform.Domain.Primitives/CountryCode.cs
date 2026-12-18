using System.Text.RegularExpressions;

namespace Diyarak.Platform.Domain.Primitives;

public sealed partial record CountryCode
{
    [GeneratedRegex("^[A-Z]{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
    private CountryCode(string value) => Value = value;
    public string Value { get; }
    public static CountryCode Syria { get; } = new("SY");
    public static CountryCode Create(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        string normalized = value.Trim().ToUpperInvariant();
        return Pattern().IsMatch(normalized) ? new CountryCode(normalized) : throw new ArgumentException("Country code must contain two letters.", nameof(value));
    }
    public override string ToString() => Value;
}
