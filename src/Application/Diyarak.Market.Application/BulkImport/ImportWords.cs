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
        ("description", ["description", "وصف الإعلان", "الوصف"]),
        ("publishingRole", ["publishingRole", "صفة المعلن"]),
        ("transactionIntent", ["transactionIntent", "نوع العرض"]),
        ("price", ["price", "السعر"]),
        ("currency", ["currency", "العملة"]),
        ("rentPeriod", ["rentPeriod", "الإيجار عن"]),
        ("isOnRequest", ["isOnRequest", "السعر عند الطلب"]),
        ("isNegotiable", ["isNegotiable", "قابل للتفاوض", "السعر قابل للتفاوض"]),
        ("allowCalls", ["allowCalls", "اتصال"]),
        ("allowWhatsApp", ["allowWhatsApp", "واتساب"]),
        ("livingArea", ["livingArea", "المساحة (م²)", "المساحة"]),
        ("totalRooms", ["totalRooms", "عدد الغرف", "الغرف"]),
        ("bedroomCount", ["bedroomCount", "غرف النوم"]),
        ("bathroomCount", ["bathroomCount", "الحمامات"]),
        ("floorNumber", ["floorNumber", "الطابق"]),
        ("buildingFloorCount", ["buildingFloorCount", "عدد طوابق البناء"]),
        ("constructionYear", ["constructionYear", "سنة البناء"]),
        ("parkingSpaceCount", ["parkingSpaceCount", "عدد مواقف السيارات", "مواقف السيارات", "المواقف"]),
        ("features", ["features", "المزايا"]),
        ("finishingLevel", ["finishingLevel", "الإكساء"]),
        ("legalTitleType", ["legalTitleType", "الوضع القانوني"]),
        ("commercialSubtype", ["commercialSubtype", "نوع العقار التجاري"]));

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

    private static readonly Dictionary<string, FinishingLevel> FinishingLevels = Index<FinishingLevel>(
        (FinishingLevel.Unfinished, ["على العظم"]),
        (FinishingLevel.PartiallyFinished, ["إكساء جزئي", "جزئي"]),
        (FinishingLevel.Standard, ["إكساء عادي", "عادي"]),
        (FinishingLevel.Deluxe, ["ديلوكس"]),
        (FinishingLevel.SuperDeluxe, ["سوبر ديلوكس"]));

    private static readonly Dictionary<string, LegalTitleType> LegalTitles = Index<LegalTitleType>(
        (LegalTitleType.GreenTitleDeed, ["طابو أخضر"]),
        (LegalTitleType.AgriculturalTitleDeed, ["طابو زراعي"]),
        (LegalTitleType.TitleDeedShares, ["طابو أسهم"]),
        (LegalTitleType.CourtRuling, ["حكم محكمة"]),
        (LegalTitleType.NotarizedPowerOfAttorney, ["وكالة كاتب عدل"]),
        (LegalTitleType.HousingCooperativeAllocation, ["جمعية سكنية / تخصص", "جمعية سكنية"]),
        (LegalTitleType.KeyMoneyTenancy, ["فروغ"]));

    private static readonly Dictionary<string, CommercialPropertySubtype> CommercialSubtypes = Index<CommercialPropertySubtype>(
        (CommercialPropertySubtype.OfficeOrPractice, ["مكتب / عيادة", "مكتب", "عيادة"]),
        (CommercialPropertySubtype.RestaurantOrHotel, ["مطعم / فندق", "مطعم", "فندق"]),
        (CommercialPropertySubtype.HallOrProduction, ["مستودع / صالة إنتاج", "مستودع"]),
        (CommercialPropertySubtype.Retail, ["محل تجاري", "محل"]),
        (CommercialPropertySubtype.CommercialPlot, ["أرض تجارية"]));

    private static readonly Dictionary<string, PropertyFeature> Features = Index<PropertyFeature>(
        (PropertyFeature.FittedKitchen, ["مطبخ مجهز"]),
        (PropertyFeature.Elevator, ["مصعد"]),
        (PropertyFeature.BalconyOrTerrace, ["شرفة / تراس", "شرفة", "تراس", "بلكون"]),
        (PropertyFeature.GuestToilet, ["حمام ضيوف"]),
        (PropertyFeature.GardenOrSharedGardenUse, ["حديقة"]),
        (PropertyFeature.Basement, ["قبو"]),
        (PropertyFeature.StepFreeAccess, ["مدخل بدون درج"]),
        (PropertyFeature.SuitableForVacationRental, ["مناسب للإيجار السياحي", "إيجار سياحي"]),
        (PropertyFeature.HistoricMonument, ["بناء تراثي"]),
        (PropertyFeature.GarageOrParkingSpace, ["كراج / موقف", "كراج", "موقف"]),
        (PropertyFeature.SolarPowerSystem, ["طاقة شمسية"]),
        (PropertyFeature.GeneratorSubscription, ["اشتراك أمبير", "أمبير", "أمبيرات"]),
        (PropertyFeature.WaterTank, ["خزان مياه", "خزان"]),
        (PropertyFeature.WaterWell, ["بئر"]),
        (PropertyFeature.CentralHeating, ["تدفئة مركزية"]),
        (PropertyFeature.AirConditioning, ["تكييف", "مكيف"]),
        (PropertyFeature.Furnished, ["مفروش"]),
        (PropertyFeature.SecurityGuard, ["حارس"]));

    private static readonly Dictionary<string, int> Floors = Index<int>(
        (0, ["أرضي", "الطابق الأرضي"]),
        (-1, ["قبو"]));

    private static readonly Dictionary<string, string> Currencies = Index<string>(
        ("USD", ["USD", "دولار", "دولار أمريكي"]),
        // A bare "pound" could mean the old one, a hundredfold of the price (ADR-0214).
        ("SYP", ["SYP", "ليرة جديدة", "ليرة سورية جديدة", "ل.س جديدة"]),
        ("EUR", ["EUR", "يورو"]));

    private static readonly Dictionary<string, RentPeriod> RentPeriods = Index<RentPeriod>(
        (RentPeriod.Month, ["شهر", "شهري", "شهرياً"]),
        (RentPeriod.Year, ["سنة", "سنوي", "سنوياً"]),
        (RentPeriod.Day, ["يوم", "يومي", "يومياً"]));

    private static readonly Dictionary<string, bool> Answers = Index<bool>(
        (true, ["true", "yes", "1", "نعم"]),
        (false, ["false", "no", "0", "لا"]));

    public static string? Column(string text) => Columns.GetValueOrDefault(PlaceName.Key(text));

    public static PropertyCategory? Category(string? text) => Find(Categories, text);

    public static PublishingRole? Role(string? text) => Find(Roles, text);

    public static TransactionIntent? Intent(string? text) => Find(Intents, text);

    public static SyrianGovernorate? Governorate(string? text) => Find(Governorates, text);

    public static FinishingLevel? Finishing(string? text) => Find(FinishingLevels, text);

    public static LegalTitleType? LegalTitle(string? text) => Find(LegalTitles, text);

    public static CommercialPropertySubtype? CommercialSubtype(string? text) => Find(CommercialSubtypes, text);

    public static PropertyFeature? Feature(string? text) => Find(Features, text);

    /// <summary>The floor as a word or a number, negative for basements.</summary>
    public static int? Floor(string? text)
    {
        if (Find(Floors, text) is { } named)
            return named;

        // Marks for the direction of writing may stand before the sign.
        string number = (text ?? "").Trim(' ', '\u200E', '\u200F', '\u061C');
        bool below = number.StartsWith('-') || number.StartsWith('\u2212');
        decimal? floor = TypedNumber.Read(below ? number[1..] : number) is { } value ? below ? -value : value : null;

        return floor is >= Property.Property.MinimumFloorNumber and <= Property.Property.MaximumFloorNumber && decimal.Truncate(floor.Value) == floor
            ? (int)floor.Value
            : null;
    }

    public static RentPeriod? Period(string? text) => Find(RentPeriods, text);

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
