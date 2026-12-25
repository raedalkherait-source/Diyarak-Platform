using Diyarak.Market.Application.Moderation;

namespace Diyarak.Api.Moderation;

/// <summary>
/// <c>Moderation:ReviewBeforePublication</c>: <c>Off</c> (the default), <c>NewPublishers</c> or
/// <c>All</c> (ADR-0108). Validated at startup, so a typo cannot silently turn review off.
/// </summary>
internal static class ReviewBeforePublicationSetting
{
    public const string Key = $"{ModeratorOptions.SectionName}:ReviewBeforePublication";

    internal static ReviewBeforePublicationMode Load(IConfiguration configuration)
    {
        string? value = configuration[Key];
        if (string.IsNullOrWhiteSpace(value))
            return ReviewBeforePublicationMode.Off;

        // Names only: Enum.TryParse would also accept numbers such as "7".
        foreach (ReviewBeforePublicationMode mode in Enum.GetValues<ReviewBeforePublicationMode>())
        {
            if (string.Equals(value.Trim(), mode.ToString(), StringComparison.OrdinalIgnoreCase))
                return mode;
        }

        throw new InvalidOperationException($"'{Key}' must be Off, NewPublishers or All.");
    }
}
