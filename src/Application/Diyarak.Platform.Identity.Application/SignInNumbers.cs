using System.Text.RegularExpressions;
using Diyarak.Platform.Domain.Primitives;

namespace Diyarak.Platform.Identity.Application;

/// <summary>Numbers that a code is never sent to, because the paid message would reach no phone of a person (ADR-0289).</summary>
public static partial class SignInNumbers
{
    /// <summary>Satellites and international networks (+870, +878, +881 to +883, +888), and services that charge the caller or the called (+800, +808, +979).</summary>
    [GeneratedRegex(@"^\+(800|808|870|878|881|882|883|888|979)", RegexOptions.CultureInvariant)]
    private static partial Regex NoCountry();

    [GeneratedRegex(@"^\+9639[0-9]{8}$", RegexOptions.CultureInvariant)]
    private static partial Regex SyrianMobile();

    public static bool CanReceiveCode(PhoneNumber phoneNumber)
    {
        ArgumentNullException.ThrowIfNull(phoneNumber);
        return phoneNumber.Value.StartsWith("+963", StringComparison.Ordinal)
            ? SyrianMobile().IsMatch(phoneNumber.Value)
            : !NoCountry().IsMatch(phoneNumber.Value);
    }
}
