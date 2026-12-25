using Diyarak.Market.Listing;
using Diyarak.Market.Property;

namespace Diyarak.Market.Application.BulkImport;

/// <summary>
/// The names of columns and values that an import file may use (ADR-0128): the names of the API, and
/// the Arabic names that the portal shows, in any of their spellings.
/// </summary>
internal static class ImportWords
{
    private static readonly Dictionary<string, string> Columns = Index<string>(
        ("category", ["category", "نوع العقار"]),
        ("city", ["city", "المدينة"]),
        ("governorate", ["governorate", "المحافظة"]),
        ("district", ["district", "الحي"]),
        ("headline", ["headline", "عنوان الإعلان", "العنوان"]),
        ("publishingRole", ["publishingRole", "صفة المعلن"]),
        ("transactionIntent", ["transactionIntent", "نوع العرض"]),
        ("price", ["price", "السعر"]),
        ("currency", ["currency", "العملة"]),
        ("isOnRequest", ["isOnRequest", "السعر عند الطلب"]),
        ("allowCalls", ["allowCalls", "اتصال"]),
        ("allowWhatsApp", ["allowWhatsApp", "واتساب"]));

    private static readonly Dictionary<string, PropertyCategory> Categories = Index<PropertyCategory>(
        (PropertyCategory.Apartment, ["شقة"]),
        (PropertyCategory.House, ["بيت"]),
        (PropertyCategory.Plot, ["أرض"]),
        (PropertyCategory.InvestmentProperty, ["عقار استثماري"]),
        (PropertyCategory.GarageOrParkingSpace, ["كراج / موقف", "كراج", "موقف"]),
        (PropertyCategory.CommercialProperty, ["عقار تجاري"]));

    private static readonly Dictionary<string, PublishingRole> Roles = Index<PublishingRole>(
        (PublishingRole.Owner, ["المالك"]),
        (PublishingRole.Tenant, ["المستأجر"]),
        (PublishingRole.ProfessionalOrAgent, ["مكتب عقاري"]));

    private static readonly Dictionary<string, TransactionIntent> Intents = Index<TransactionIntent>(
        (TransactionIntent.Sell, ["للبيع", "بيع"]),
        (TransactionIntent.Rent, ["للإيجار", "إيجار"]),
        (TransactionIntent.RentForLimitedPeriod, ["إيجار مؤقت"]));

    private static readonly Dictionary<string, SyrianGovernorate> Governorates = Index<SyrianGovernorate>(
        (SyrianGovernorate.Damascus, ["دمشق"]),
        (SyrianGovernorate.RifDimashq, ["ريف دمشق"]),
        (SyrianGovernorate.Aleppo, ["حلب"]),
        (SyrianGovernorate.Homs, ["حمص"]),
        (SyrianGovernorate.Hama, ["حماة"]),
        (SyrianGovernorate.Latakia, ["اللاذقية"]),
        (SyrianGovernorate.Tartus, ["طرطوس"]),
        (SyrianGovernorate.Idlib, ["إدلب"]),
        (SyrianGovernorate.Daraa, ["درعا"]),
        (SyrianGovernorate.AsSuwayda, ["السويداء"]),
        (SyrianGovernorate.Quneitra, ["القنيطرة"]),
        (SyrianGovernorate.DeirEzZor, ["دير الزور"]),
        (SyrianGovernorate.Raqqa, ["الرقة"]),
        (SyrianGovernorate.AlHasakah, ["الحسكة"]));

    private static readonly Dictionary<string, string> Currencies = Index<string>(
        ("USD", ["USD", "دولار", "دولار أمريكي"]),
        ("SYP", ["SYP", "ليرة", "ليرة سورية", "ل.س"]),
        ("EUR", ["EUR", "يورو"]));

    private static readonly Dictionary<string, bool> Answers = Index<bool>(
        (true, ["true", "yes", "1", "نعم"]),
        (false, ["false", "no", "0", "لا"]));

    public static string? Column(string text) => Columns.GetValueOrDefault(PlaceName.Key(text));

    public static PropertyCategory? Category(string? text) => Find(Categories, text);

    public static PublishingRole? Role(string? text) => Find(Roles, text);

    public static TransactionIntent? Intent(string? text) => Find(Intents, text);

    public static SyrianGovernorate? Governorate(string? text) => Find(Governorates, text);

    public static bool? Answer(string? text) => Find(Answers, text);

    public static string? Currency(string? text) =>
        text?.Trim() switch
        {
            "$" => "USD",
            "€" => "EUR",
            _ => Currencies.GetValueOrDefault(PlaceName.Key(text)),
        };

    private static T? Find<T>(Dictionary<string, T> words, string? text)
        where T : struct =>
        words.TryGetValue(PlaceName.Key(text), out T value) ? value : null;

    private static Dictionary<string, T> Index<T>(params (T Value, string[] Names)[] entries)
        where T : notnull
    {
        var index = new Dictionary<string, T>(StringComparer.Ordinal);

        foreach ((T value, string[] names) in entries)
        {
            if (value is Enum)
                index[PlaceName.Key(value.ToString())] = value;
            foreach (string name in names)
                index[PlaceName.Key(name)] = value;
        }

        return index;
    }
}
