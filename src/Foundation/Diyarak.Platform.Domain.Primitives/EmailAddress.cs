using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Diyarak.Platform.Domain.Primitives;

/// <summary>
/// An address that any mail server takes: letters without accents, no quotes, no comments and a domain with a dot.
/// </summary>
public sealed partial record EmailAddress
{
    /// <summary>The longest address that a mail server accepts (RFC 5321).</summary>
    public const int MaximumLength = 254;

    private EmailAddress(string value) => Value = value;

    public string Value { get; }

    public static EmailAddress Create(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return TryCreate(value, out EmailAddress? email)
            ? email
            : throw new ArgumentException("Invalid email address.", nameof(value));
    }

    public static bool TryCreate(string? value, [NotNullWhen(true)] out EmailAddress? email)
    {
        string normalized = value?.Trim().ToLowerInvariant() ?? string.Empty;
        email = normalized.Length <= MaximumLength && normalized.IndexOf('@', StringComparison.Ordinal) <= 64 && Pattern().IsMatch(normalized) ? new EmailAddress(normalized) : null;
        return email is not null;
    }

    public override string ToString() => Value;

    [GeneratedRegex(
        @"\A[a-z0-9!#$%&'*+/=?^_`{|}~-]+(\.[a-z0-9!#$%&'*+/=?^_`{|}~-]+)*@([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])\z",
        RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture | RegexOptions.NonBacktracking)]
    private static partial Regex Pattern();
}
