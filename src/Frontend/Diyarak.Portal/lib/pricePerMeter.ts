import type { PriceReportEntry } from "./api";
import { formatNumber, formatRent } from "./format";
import type { ListingPrice, PublicListingArea } from "./types";

/** The factors of Area.ConvertTo in the API. */
const squareMeters: Record<string, number> = { SquareMeter: 1, SquareFoot: 0.09290304, Hectare: 10_000, Dunum: 1_000 };

/** Below this an area is most likely mistyped; the price report leaves such listings out too (ADR-0088). */
const smallestArea = 10;

/** Small amounts, as of rents, keep two decimals. */
const rounded = (amount: number): number => (amount < 100 ? Math.round(amount * 100) / 100 : Math.round(amount));

/** The price of a square metre, or null without a price or a sensible area (ADR-0227). */
export function pricePerMeter(price: ListingPrice, area: PublicListingArea | null): number | null {
  const meters = area ? area.value * (squareMeters[area.unit] ?? 0) : 0;
  if (price.isOnRequest || !price.amount || meters < smallestArea) return null;
  return price.amount / meters;
}

/** As pricePerMeter, in words, e.g. "1,250 $" or "3.5 $ شهرياً"; empty when it is not known. */
export function pricePerMeterText(price: ListingPrice, area: PublicListingArea | null): string {
  const amount = pricePerMeter(price, area);
  // So cheap that it would read as nothing.
  return amount === null || rounded(amount) === 0 ? "" : formatRent(rounded(amount), price.currency, price.rentPeriod);
}

/**
 * The median price of a square metre among the published listings of the governorate for the same kind, offer and
 * currency, e.g. "1,167 $ (من 8 إعلانات)"; empty when the report has none. Rents are reported by the month (ADR-0224).
 */
export function medianPerMeterText(
  entries: PriceReportEntry[],
  listing: { governorate: string | null; category: string; transactionIntent: string; currency: string | null },
): string {
  const entry = entries.find((candidate) =>
    candidate.area === listing.governorate && candidate.propertyCategory === listing.category &&
    candidate.transactionIntent === listing.transactionIntent && candidate.currency === listing.currency);
  if (!entry?.medianPricePerSquareMeter) return "";
  const amount = formatRent(rounded(entry.medianPricePerSquareMeter), entry.currency, listing.transactionIntent === "Sell" ? null : "Month");
  const count = entry.areaListingCount;
  return `${amount} (من ${formatNumber(count)} ${count % 100 >= 3 && count % 100 <= 10 ? "إعلانات" : "إعلاناً"})`;
}
