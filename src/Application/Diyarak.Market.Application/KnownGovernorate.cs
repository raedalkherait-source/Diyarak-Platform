using Diyarak.Market.Property;

namespace Diyarak.Market.Application;

/// <summary>
/// Agencies, contractors and projects keep their governorate as text. Only the names of the fourteen
/// governorates are accepted, since every visitor's page shows what is stored (ADR-0161).
/// </summary>
internal static class KnownGovernorate
{
    private static readonly HashSet<string> Names = [.. Enum.GetNames<SyrianGovernorate>()];

    internal static bool Includes(string? governorate) =>
        governorate is not null && Names.Contains(governorate.Trim());
}
