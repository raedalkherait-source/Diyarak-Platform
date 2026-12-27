using System.Text.RegularExpressions;
using Diyarak.Market.Company;
using Diyarak.Market.Property;

namespace Diyarak.Market.Application.Agencies;

/// <summary>
/// Compares the names of agencies the way visitors read them (ADR-0197): مكتب الأمل العقاري, الأمل للعقارات
/// and شركة الامل are one name.
/// </summary>
public static partial class AgencyName
{
    /// <summary>Words that say what an agency is, not which one, as <see cref="PlaceName.Key"/> writes them.</summary>
    private static readonly HashSet<string> GenericWords = new(
        new[]
        {
            "مكتب", "المكتب", "شركة", "الشركة", "مؤسسة", "المؤسسة", "وكالة", "الوكالة", "مجموعة",
            "عقار", "عقاري", "العقاري", "عقارية", "العقارية", "عقارات", "العقارات", "للعقار", "للعقارات",
            "تجارة", "للتجارة", "والتجارة", "خدمات", "للخدمات",
            "agency", "company", "office", "estate", "properties", "real", "realty",
        }.Select(PlaceName.Key),
        StringComparer.Ordinal);

    /// <summary>Equal for all spellings of a name; empty when it has no letter or digit.</summary>
    public static string Key(string name)
    {
        string specific = string.Join(' ', Separators().Split(name).Where(word => !GenericWords.Contains(PlaceName.Key(word))));
        string key = PlaceName.Key(specific);
        return key.Length > 0 ? key : PlaceName.Key(name);
    }

    [GeneratedRegex(@"[^\p{L}\p{M}\p{N}\p{Cf}]+")]
    private static partial Regex Separators();
}

/// <summary>An agency by its name, for comparing it with others.</summary>
public sealed record NamedAgency(Guid Id, string Name, string City, AgencyVerificationStatus Status, bool IsSuspended);

public interface IAgencyNameQuery
{
    /// <summary>The names of all agencies, or only of verified ones, ordered by name.</summary>
    public Task<IReadOnlyList<NamedAgency>> ListAsync(bool verifiedOnly, CancellationToken cancellationToken = default);
}

/// <summary>Shows moderators which other agencies have the name of the ones they decide about (ADR-0197).</summary>
public sealed class FindAgencyNamesakesUseCase(IAgencyNameQuery names)
{
    /// <returns>The other agencies with the same name, keyed by agency; agencies without any are left out.</returns>
    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<NamedAgency>>> ExecuteAsync(
        IReadOnlyCollection<Agency> agencies,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(agencies);
        var found = new Dictionary<Guid, IReadOnlyList<NamedAgency>>();
        if (agencies.Count == 0)
            return found;

        ILookup<string, NamedAgency> byKey = (await names.ListAsync(verifiedOnly: false, cancellationToken))
            .ToLookup(agency => AgencyName.Key(agency.Name), StringComparer.Ordinal);

        foreach (Agency agency in agencies)
        {
            string key = AgencyName.Key(agency.Name);
            NamedAgency[] others = key.Length == 0 ? [] : [.. byKey[key].Where(other => other.Id != agency.Id)];
            if (others.Length > 0)
                found[agency.Id] = others;
        }

        return found;
    }
}
