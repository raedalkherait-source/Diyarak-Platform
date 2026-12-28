import { isAvailabilityDate } from "./availability";
import { areaUnitNames, governorateLabels, label } from "./labels";
import { hasFeature, hasField } from "./propertyKinds";
import { typedNumber } from "./typedNumber";

/** Query parameters the portal forwards to the public listing API. Anything else is dropped. */
export const forwardedSearchKeys = [
  "transactionIntent",
  "propertyCategory",
  "commercialSubtype",
  "governorate",
  "district",
  "q",
  "city",
  "priceMin",
  "priceMax",
  "priceCurrency",
  "livingAreaMin",
  "livingAreaMax",
  "livingAreaUnit",
  "bedroomCountMin",
  "bathroomCountMin",
  "constructionYearMin",
  "floorMin",
  "floorMax",
  "parkingSpaceCountMin",
  "availableBy",
  "negotiable",
  "legalTitleType",
  "finishingLevel",
  "propertyFeature",
  "bbox",
  "sort",
  "page",
] as const;

export const sortOptions: Record<string, string> = {
  newest: "الأحدث",
  price_asc: "السعر: من الأقل",
  price_desc: "السعر: من الأعلى",
  area_desc: "المساحة: من الأكبر",
  meter_price_asc: "سعر المتر: من الأقل",
};

/** One market in two governorates. The API takes them one by one, an address as one word (ADR-0239). */
const damascusAndRif = { word: "DamascusAndRif", governorates: ["Damascus", "RifDimashq"], name: "دمشق وريفها" };

/** The places that the search offers. */
export const searchPlaces: Record<string, string> = { [damascusAndRif.word]: damascusAndRif.name, ...governorateLabels };

const isDamascusAndRif = (query: URLSearchParams): boolean => {
  const governorates = query.getAll("governorate");
  return governorates.length === 2 && damascusAndRif.governorates.every((governorate) => governorates.includes(governorate));
};

/** The governorates of an API query, in words; empty without one. */
export function placeText(query: URLSearchParams): string {
  if (isDamascusAndRif(query)) return damascusAndRif.name;
  return query.getAll("governorate").map((governorate) => label(governorateLabels, governorate)).filter(Boolean).join(" و");
}

const repeatableKeys = new Set(["transactionIntent", "propertyCategory", "governorate", "legalTitleType", "finishingLevel", "propertyFeature"]);
/** The number fields of the search form, as the page names them. */
const numberFields: Record<string, string> = {
  priceMin: "السعر من",
  priceMax: "السعر إلى",
  livingAreaMin: "المساحة من",
  livingAreaMax: "المساحة إلى",
  bedroomCountMin: "غرف النوم",
  bathroomCountMin: "الحمامات",
  constructionYearMin: "سنة البناء",
  parkingSpaceCountMin: "مواقف السيارات",
};

/** The filters that do not fit every kind of property, with the field of the listing form that they are about. */
const fieldFilters: Record<string, string> = {
  bedroomCountMin: "bedroomCount",
  bathroomCountMin: "bathroomCount",
  constructionYearMin: "constructionYear",
  floorMin: "floorNumber",
  floorMax: "floorNumber",
  parkingSpaceCountMin: "parkingSpaceCount",
  finishingLevel: "finishingLevel",
};

/** The floors that the search offers, from the cellar up (ADR-0236). */
export const searchFloors = Array.from({ length: 12 }, (_, i) => i - 1);

/** The API refuses a range that ends before it starts. */
const ranges = [["priceMin", "priceMax"], ["livingAreaMin", "livingAreaMax"], ["floorMin", "floorMax"]] as const;

export const defaultPageSize = 12;

export type RawSearchParams = Record<string, string | string[] | undefined>;

/** Normalises user-supplied search parameters into a clean API query. */
export function toApiQuery(params: RawSearchParams, pageSize: number = defaultPageSize): URLSearchParams {
  const query = new URLSearchParams();

  for (const key of forwardedSearchKeys) {
    const raw = params[key];
    const values = (Array.isArray(raw) ? raw : raw === undefined ? [] : [raw])
      .map((value) => value.trim())
      .filter((value) => value.length > 0 && value.length <= 100);

    const accepted = repeatableKeys.has(key) ? values : values.slice(0, 1);

    for (const typed of accepted) {
      const value = key in numberFields || key === "page" ? searchNumber(typed) : typed;
      if (value === null) continue;
      if (key === "bbox" && !parseBbox(value)) continue;
      if ((key === "floorMin" || key === "floorMax") && !searchFloors.map(String).includes(value)) continue;
      if (key === "availableBy" && !isAvailabilityDate(value, new Date())) continue;
      if (key === "negotiable" && value !== "true") continue;
      if (key === "sort" && !Object.hasOwn(sortOptions, value)) continue;
      query.append(key, value);
    }
  }

  if (query.getAll("governorate").includes(damascusAndRif.word)) {
    query.delete("governorate");
    for (const governorate of damascusAndRif.governorates) query.append("governorate", governorate);
  }

  // "From 90,000 to 50,000" means what lies between them.
  for (const [from, to] of ranges) {
    const [low, high] = [query.get(from), query.get(to)];
    if (low === null || high === null || Number(low) <= Number(high)) continue;
    query.set(from, high);
    query.set(to, low);
  }

  // Left over from before another kind of property was chosen: no flat is a shop.
  if (query.has("propertyCategory") && !query.getAll("propertyCategory").includes("CommercialProperty")) query.delete("commercialSubtype");

  // Nor has land bedrooms: such a filter would find nothing, and is hidden (ADR-0233).
  const categories = query.getAll("propertyCategory");
  if (categories.length > 0) {
    for (const [key, field] of Object.entries(fieldFilters))
      if (!categories.some((category) => hasField(category, field))) query.delete(key);
    const features = query.getAll("propertyFeature");
    query.delete("propertyFeature");
    for (const feature of features) if (categories.some((category) => hasFeature(category, feature))) query.append("propertyFeature", feature);
  }

  // A currency only makes sense together with a price bound.
  if (!query.has("priceMin") && !query.has("priceMax")) query.delete("priceCurrency");
  else if (!query.has("priceCurrency")) query.set("priceCurrency", "USD");

  // As with the currency. Square metres are what a search without a unit means (ADR-0229).
  if (!query.has("livingAreaMin") && !query.has("livingAreaMax")) query.delete("livingAreaUnit");
  else if (!Object.hasOwn(areaUnitNames, query.get("livingAreaUnit") ?? "")) query.set("livingAreaUnit", "SquareMeter");

  const page = Number(query.get("page") ?? "1");
  query.set("page", String(Number.isInteger(page) && page >= 1 ? page : 1));
  query.set("pageSize", String(pageSize));

  return query;
}

function searchNumber(typed: string): string | null {
  const value = typedNumber(typed);
  return value?.startsWith("-") ? null : value;
}

/** What the results sorted by price cannot show: the site knows no exchange rate (ADR-0211). */
export function priceOrderNote(params: RawSearchParams): string | null {
  const query = toApiQuery(params);
  const sort = query.get("sort") ?? "";
  if (sort === "meter_price_asc") {
    const last = "الإعلانات التي لم يُذكر سعرها أو مساحتها";
    return query.has("priceCurrency") ? `في الآخر ${last}.` : `سعر المتر بالدولار أولاً، ثم بالليرة السورية، ثم ${last}.`;
  }
  // With a price from or to, the search is in one currency, and only listings with a price are found.
  if (!["price_asc", "price_desc"].includes(sort) || query.has("priceCurrency")) return null;
  return "الأسعار بالدولار أولاً، ثم بالليرة السورية، ثم الإعلانات التي لم يُذكر سعرها.";
}

/** Names of the number fields that hold something else, which the search leaves out. */
export function unreadNumbers(params: RawSearchParams): string[] {
  return Object.entries(numberFields)
    .filter(([key]) => {
      const field = fieldFilters[key];
      const category = firstValue(params.propertyCategory);
      if (field && !hasField(category, field)) return false;
      const typed = firstValue(params[key]).trim();
      return typed !== "" && searchNumber(typed) === null;
    })
    .map(([, name]) => name);
}

/**
 * Makes an address of an API query. It names the unit only when it is not square metres: addresses shared and saved
 * before stay the same. Damascus with its countryside is one word, as in the form.
 */
function asAddress(query: URLSearchParams): void {
  if (isDamascusAndRif(query)) query.set("governorate", damascusAndRif.word);
  if (query.get("livingAreaUnit") === "SquareMeter") query.delete("livingAreaUnit");
}

/** Builds a portal search URL for another page while keeping the current filters. */
export function pageHref(params: RawSearchParams, page: number): string {
  const query = toApiQuery(params);
  query.delete("pageSize");
  asAddress(query);
  query.set("page", String(page));
  return `/search?${query.toString()}`;
}

export function firstValue(value: string | string[] | undefined): string {
  return (Array.isArray(value) ? value[0] : value) ?? "";
}

/** What the field for the place shows for a search. */
export function chosenPlace(params: RawSearchParams): string {
  const query = toApiQuery(params);
  asAddress(query);
  return query.get("governorate") ?? "";
}

/** The filters of a search, without paging, as stored for a saved search. */
export function savedSearchQuery(params: RawSearchParams): string {
  const query = toApiQuery(params);
  query.delete("page");
  query.delete("pageSize");
  return query.toString();
}

/** As in the saved search use case. */
const maximumSavedSearchName = 80;

/** The words of a search as a name the API takes: many features or a long word make them longer. */
export function savedSearchName(words: string): string {
  return words.length <= maximumSavedSearchName ? words : `${words.slice(0, maximumSavedSearchName - 1).trimEnd()}…`;
}

/** Portal URL that reopens a saved search (the portal re-adds derived parameters itself). */
export function savedSearchHref(query: string): string {
  const params = new URLSearchParams(query);
  asAddress(params);
  const text = params.toString();
  return text ? `/search?${text}` : "/search";
}

export interface MapBounds {
  south: number;
  west: number;
  north: number;
  east: number;
}

/** Parses "south,west,north,east" (the API's bbox format); invalid or oversized boxes are rejected. */
export function parseBbox(value: string): MapBounds | null {
  const parts = value.split(",");
  if (parts.length !== 4 || parts.some((part) => !/^-?\d{1,3}(\.\d{1,6})?$/.test(part))) return null;
  const [south = NaN, west = NaN, north = NaN, east = NaN] = parts.map(Number);
  const valid =
    south >= -90 && north <= 90 && west >= -180 && east <= 180 &&
    south < north && west < east && north - south <= 8 && east - west <= 8;
  return valid ? { south, west, north, east } : null;
}

export function formatBbox(bounds: MapBounds): string {
  const fixed = (value: number) => (Math.round(value * 1e4) / 1e4).toString();
  return [bounds.south, bounds.west, bounds.north, bounds.east].map(fixed).join(",");
}

/** The current search with a map area (and back to page 1), or without one when bounds is null. */
export function searchWithArea(query: string, bounds: MapBounds | null): string {
  const params = new URLSearchParams(query);
  params.delete("page");
  params.delete("pageSize");
  asAddress(params);
  if (bounds) params.set("bbox", formatBbox(bounds));
  else params.delete("bbox");
  const text = params.toString();
  return text ? `/search?${text}` : "/search";
}
