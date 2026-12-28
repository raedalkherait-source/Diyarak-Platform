import { formatAmount, formatArea, formatFloor } from "./format";
import { categoryLabels, categoryPluralLabels, commercialSubtypeLabels, commercialSubtypePluralLabels, featureLabels, finishingLevelLabels, label, legalTitleLabels, transactionIntentLabels } from "./labels";
import { dayFormat } from "./projectCompletion";
import { firstValue, parseBbox, placeText, savedSearchHref, savedSearchQuery, toApiQuery, type RawSearchParams } from "./search";
import type { PublicListingPage } from "./types";

/** What a search looks for, in words. */
export function describeSearch(params: RawSearchParams): string {
  const intent = label(transactionIntentLabels, firstValue(params.transactionIntent));
  const query = toApiQuery(params);
  const category =
    label(commercialSubtypePluralLabels, query.get("commercialSubtype")) || label(categoryPluralLabels, firstValue(params.propertyCategory)) || "عقارات";
  const typed = query.get("q");
  const features = query.getAll("propertyFeature").map((feature) => label(featureLabels, feature)).filter(Boolean);
  const words = (features.length > 0 ? `، المزايا: ${features.join("، ")}` : "") + (typed ? `، فيها «${typed}»` : "");
  const place = firstValue(params.district) || placeText(query) || "سوريا";
  if (parseBbox(firstValue(params.bbox))) return [category, intent, "ضمن منطقة على الخريطة"].filter(Boolean).join(" ") + words;
  return [category, intent, "في", place].filter(Boolean).join(" ") + words;
}

interface Condition {
  /** The search parameters that make it up. */
  keys: string[];
  /** The one of them without which it says nothing. */
  needs?: string;
  text: (query: URLSearchParams) => string;
}

const named = (key: string, name: string, labels?: Record<string, string>): Condition => ({
  keys: [key],
  text: (query) => `${name}: ${query.getAll(key).map((value) => (labels && label(labels, value)) || value).join("، ")}`,
});

const between = (min: string | null, max: string | null) => [min && `من ${min}`, max && (min ? `إلى ${max}` : `حتى ${max}`)].filter(Boolean).join(" ");

const activeConditions = (query: URLSearchParams) => conditions.filter(({ keys, needs }) => (needs ? [needs] : keys).some((key) => query.has(key)));

/** The conditions of a search, those that matter least to most people first. */
const conditions: Condition[] = [
  named("q", "كلمة في الإعلان"),
  named("propertyFeature", "المزايا", featureLabels),
  { keys: ["negotiable"], text: () => "السعر قابل للتفاوض" },
  { keys: ["availableBy"], text: (query) => `جاهز للاستلام بتاريخ: ${dayFormat.format(new Date(`${query.get("availableBy")}T00:00:00Z`))}` },
  { keys: ["constructionYearMin"], text: (query) => `سنة البناء: من ${query.get("constructionYearMin")}` },
  { keys: ["parkingSpaceCountMin"], text: (query) => `مواقف السيارات: ${query.get("parkingSpaceCountMin")} على الأقل` },
  { keys: ["bathroomCountMin"], text: (query) => `الحمامات: ${query.get("bathroomCountMin")} على الأقل` },
  {
    keys: ["floorMin", "floorMax"],
    text: (query) => {
      const floor = (key: string) => (query.has(key) ? formatFloor(Number(query.get(key)), null) : null);
      return `الطابق: ${between(floor("floorMin"), floor("floorMax"))}`;
    },
  },
  named("finishingLevel", "الإكساء", finishingLevelLabels),
  named("legalTitleType", "الوضع القانوني", legalTitleLabels),
  {
    keys: ["livingAreaMin", "livingAreaMax", "livingAreaUnit"],
    text: (query) => {
      const area = (key: string) => (query.has(key) ? formatArea({ value: Number(query.get(key)), unit: query.get("livingAreaUnit") ?? "SquareMeter" }) : null);
      return `المساحة: ${between(area("livingAreaMin"), area("livingAreaMax"))}`;
    },
  },
  { keys: ["bedroomCountMin"], text: (query) => `غرف النوم: ${query.get("bedroomCountMin")} على الأقل` },
  {
    keys: ["priceMin", "priceMax", "priceCurrency"],
    text: (query) => {
      const price = (key: string) => (query.has(key) ? formatAmount(Number(query.get(key)), query.get("priceCurrency")) : null);
      return `السعر: ${between(price("priceMin"), price("priceMax"))}`;
    },
  },
  { keys: ["bbox"], text: () => "منطقة الخريطة" },
  named("district", "الحي أو المدينة"),
  named("city", "المدينة"),
  { keys: ["governorate"], text: (query) => `المحافظة: ${placeText(query)}` },
  named("commercialSubtype", "النوع التجاري", commercialSubtypeLabels),
  { ...named("propertyCategory", "نوع العقار", categoryLabels), keys: ["propertyCategory", "commercialSubtype"], needs: "propertyCategory" },
  named("transactionIntent", "نوع العرض", transactionIntentLabels),
];

export interface SearchCondition {
  text: string;
  /** The same search without this condition. */
  href: string;
}

/** Everything that narrows a search, the most important first, each with a way to take it back (ADR-0244). */
export function searchConditions(params: RawSearchParams): SearchCondition[] {
  const query = new URLSearchParams(savedSearchQuery(params));
  return activeConditions(query)
    .reverse()
    .flatMap(({ keys, text }) => {
      const left = new URLSearchParams(query);
      for (const key of keys) left.delete(key);
      if (keys[0] !== "propertyFeature") return [{ text: text(query), href: savedSearchHref(left.toString()) }];
      // Each feature was ticked on its own, so it goes on its own.
      const features = query.getAll("propertyFeature");
      return features.map((feature) => {
        const others = new URLSearchParams(left);
        for (const other of features) if (other !== feature) others.append("propertyFeature", other);
        return { text: label(featureLabels, feature) || feature, href: savedSearchHref(others.toString()) };
      });
    });
}

/** The conditions that describeSearch leaves out, such as the price: two searches can differ in nothing else. */
export function conditionsBesideName(params: RawSearchParams): string[] {
  const query = new URLSearchParams(savedSearchQuery(params));
  const named = ["q", "propertyFeature", "transactionIntent", "propertyCategory", "commercialSubtype"];
  named.push(query.has("bbox") ? "bbox" : query.has("district") ? "district" : "governorate");
  return activeConditions(query)
    .filter(({ keys }) => !named.includes(keys[0]!))
    .reverse()
    .map(({ text }) => text(query));
}

/** A search in one line, for a list of searches. */
export function describeWholeSearch(params: RawSearchParams): string {
  return [describeSearch(params), ...conditionsBesideName(params)].join("، ");
}

/** Each empty search asks the API at most this often, plus three times when none of them helps. */
const maximumConditionsTried = 8;

export interface WiderSearch {
  href: string;
  text: string;
  result: PublicListingPage;
}

export interface WiderSearches {
  /** The search without one of its conditions, for each condition that hides something. */
  without: WiderSearch[];
  /** When no single one is to blame: the narrowest simpler search that finds something. */
  simpler: WiderSearch | null;
}

/**
 * Searches close to one that found nothing, with what they find (ADR-0154). `search` returns null
 * when a search fails; it is left out then, as this only helps.
 */
export async function widerSearches(params: RawSearchParams, search: (query: URLSearchParams) => Promise<PublicListingPage | null>): Promise<WiderSearches> {
  const query = new URLSearchParams(savedSearchQuery(params));
  const active = activeConditions(query);

  const attempt = async (left: URLSearchParams, text: string): Promise<WiderSearch | null> => {
    const result = await search(toApiQuery(asParams(left))).catch(() => null);
    return result && result.items.length > 0 ? { href: savedSearchHref(left.toString()), text, result } : null;
  };

  const without = (
    await Promise.all(
      active.slice(0, maximumConditionsTried).map((condition) => {
        const left = new URLSearchParams(query);
        for (const key of condition.keys) left.delete(key);
        return attempt(left, condition.text(query));
      }),
    )
  ).filter((found) => found !== null);
  if (without.length > 0 || active.length < 2) return { without, simpler: null };

  const tried = new Set<string>();
  for (const kept of [["transactionIntent", "propertyCategory", "governorate"], ["transactionIntent", "governorate"], ["transactionIntent", "propertyCategory"]]) {
    const left = new URLSearchParams([...query].filter(([key]) => kept.includes(key)));
    if (left.size === 0 || tried.has(left.toString())) continue;
    tried.add(left.toString());
    const found = await attempt(left, describeSearch(asParams(left)));
    if (found) return { without, simpler: found };
  }
  return { without, simpler: null };
}

export function asParams(query: URLSearchParams): RawSearchParams {
  return Object.fromEntries([...new Set(query.keys())].map((key) => [key, query.getAll(key)]));
}
