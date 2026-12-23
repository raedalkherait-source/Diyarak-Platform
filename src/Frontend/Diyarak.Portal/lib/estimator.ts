import type { PriceReportEntry } from "./api";
import { toWesternDigits } from "./phone";

/** The property kinds the price report covers (PostgreSqlAreaPriceReportQuery). */
export const estimatorCategories = ["Apartment", "House", "Plot", "CommercialProperty"] as const;

/** The largest area the listing form accepts, in square metres. */
export const maximumArea = 100_000;

export type EstimateIntent = "Sell" | "Rent";

export interface Estimate {
  currency: string;
  perSquareMeter: number;
  total: number;
  /** Listings with a stated area that the price per square metre comes from. */
  listings: number;
}

/** Reads the area field: Western or Arabic digits, separators allowed; null when not usable. */
export function parseArea(input: string): number | null {
  const text = toWesternDigits(input.trim()).replace(/[\s,٬]/g, "").replace("٫", ".");
  if (!/^\d+(\.\d+)?$/.test(text)) return null;
  const value = Number(text);
  return value >= 1 && value <= maximumArea ? value : null;
}

/**
 * Estimates a value from the governorate report (ADR-0088): the median price per square metre of
 * published listings of the same kind and offer, times the area. The median, not the average, so
 * that one listing with a mistyped price or area cannot skew every estimate (ADR-0095). Prices are
 * never converted between currencies: US dollars are used when listings in them exist, otherwise
 * the currency with the most listings that state an area.
 */
export function estimate(
  entries: PriceReportEntry[],
  governorate: string,
  category: string,
  intent: EstimateIntent,
  area: number | null,
): Estimate | null {
  if (area === null) return null;
  const candidates = entries.filter(
    (entry) =>
      entry.area === governorate &&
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
