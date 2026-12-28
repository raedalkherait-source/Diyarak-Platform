import type { PriceReportEntry } from "./api";
import { inSquareMeters, maximumDunums, maximumSquareMeters } from "./area";
import { areaUnitNames, governorateLabels } from "./labels";
import { typedNumber } from "./typedNumber";
import type { PublicListingArea } from "./types";

/** The property kinds the price report covers (PostgreSqlAreaPriceReportQuery). */
export const estimatorCategories = ["Apartment", "House", "Plot", "CommercialProperty"] as const;

export type EstimateIntent = "Sell" | "Rent";

export interface Estimate {
  currency: string;
  perSquareMeter: number;
  total: number;
  /** Listings with a stated area that the price per square metre comes from. */
  listings: number;
}

/** Reads the area field, in square metres; null when not usable. The limits are those of the listing form (ADR-0228). */
export function parseArea(input: string, unit = "SquareMeter"): number | null {
  const text = typedNumber(input);
  if (text === null) return null;
  const value = Number(text);
  const [smallest, largest] = unit === "Dunum" ? [0.01, maximumDunums] : [1, maximumSquareMeters];
  return value >= smallest && value <= largest ? inSquareMeters({ value, unit }) : null;
}

/** What the estimator starts with. */
export interface EstimatorStart {
  governorate: string;
  /** As the price report spells it, or empty for the whole governorate (ADR-0235). */
  district: string;
  category: string;
  area: string;
  unit: string;
}

/** From the address of the page; what is missing or unknown there gets the usual start (ADR-0234). */
export function estimatorStart(params: Partial<Record<keyof EstimatorStart, string>>): EstimatorStart {
  const { governorate = "", district = "", category = "", area = "", unit = "" } = params;
  const known = Object.hasOwn(areaUnitNames, unit) ? unit : "SquareMeter";
  const usable = area.length <= 20 && parseArea(area, known) !== null;
  return {
    governorate: Object.hasOwn(governorateLabels, governorate) ? governorate : "Damascus",
    district: Object.hasOwn(governorateLabels, governorate) ? district.slice(0, 100) : "",
    category: (estimatorCategories as readonly string[]).includes(category) ? category : "Apartment",
    area: usable ? area : "100",
    unit: usable ? known : "SquareMeter",
  };
}

/** The estimator for a property like this one; null for kinds that the price report does not cover. */
export function estimatorHref(governorate: string, district: string | null, category: string, area: PublicListingArea | null): string | null {
  if (!(estimatorCategories as readonly string[]).includes(category)) return null;
  const params = new URLSearchParams({ governorate, category });
  if (district) params.set("district", district);
  if (area && Object.hasOwn(areaUnitNames, area.unit)) {
    params.set("area", String(area.value));
    params.set("unit", area.unit);
  }
  return `/tools/estimator?${params}`;
}

/**
 * Estimates a value from a price report (ADR-0088), for a governorate or a district of the other report: the median price per square metre of
 * published listings of the same kind and offer, times the area. The median, not the average, so
 * that one listing with a mistyped price or area cannot skew every estimate (ADR-0095). Prices are
 * never converted between currencies: US dollars are used when listings in them exist, otherwise
 * the currency with the most listings that state an area.
 */
export function estimate(
  entries: PriceReportEntry[],
  place: string,
  category: string,
  intent: EstimateIntent,
  area: number | null,
): Estimate | null {
  if (area === null) return null;
  const candidates = entries.filter(
    (entry) =>
      entry.area === place &&
      entry.propertyCategory === category &&
      entry.transactionIntent === intent &&
      entry.medianPricePerSquareMeter !== null &&
      entry.medianPricePerSquareMeter > 0,
  );
  const chosen =
    candidates.find((entry) => entry.currency === "USD") ??
    [...candidates].sort((a, b) => b.areaListingCount - a.areaListingCount)[0];
  if (!chosen) return null;

  const perSquareMeter = chosen.medianPricePerSquareMeter!;
  return {
    currency: chosen.currency,
    perSquareMeter,
    total: Math.round(perSquareMeter * area),
    listings: chosen.areaListingCount,
  };
}

/** The districts whose prices per square metre are known for this kind of property, in the order of the alphabet. */
export function districtsFor(entries: PriceReportEntry[], category: string): string[] {
  const known = entries.filter((entry) => entry.propertyCategory === category && entry.medianPricePerSquareMeter !== null);
  return [...new Set(known.map((entry) => entry.area))].sort((a, b) => a.localeCompare(b, "ar"));
}
