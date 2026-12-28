import type { PriceReportEntry } from "./api";
import { inSquareMeters } from "./area";
import { formatNumber, formatRent } from "./format";
import type { ListingPrice, PublicListingArea } from "./types";

/** Below this an area is most likely mistyped; the price report leaves such listings out too (ADR-0088). */
const smallestArea = 10;

/** Small amounts, as of rents, keep two decimals. */
const rounded = (amount: number): number => (amount < 100 ? Math.round(amount * 100) / 100 : Math.round(amount));

/** The price of a square metre, or null without a price or a sensible area (ADR-0227). */
export function pricePerMeter(price: ListingPrice, area: PublicListingArea | null): number | null {
  const meters = area ? inSquareMeters(area) : 0;
  if (price.isOnRequest || !price.amount || meters < smallestArea) return null;
  return price.amount / meters;
}

/** As pricePerMeter, in words, e.g. "1,250 $" or "3.5 $ شهرياً"; empty when it is not known. */
export function pricePerMeterText(price: ListingPrice, area: PublicListingArea | null): string {
  const amount = pricePerMeter(price, area);
  // So cheap that it would read as nothing.
  return amount === null || rounded(amount) === 0 ? "" : formatRent(rounded(amount), price.currency, price.rentPeriod);
}

interface ComparedListing {
  place: string | null;
  category: string;
  transactionIntent: string;
  currency: string | null;
}

const comparableEntry = (entries: PriceReportEntry[], listing: ComparedListing) =>
  entries.find((candidate) =>
    candidate.area === listing.place && candidate.propertyCategory === listing.category &&
    candidate.transactionIntent === listing.transactionIntent && candidate.currency === listing.currency);

/** From here on a price or an area is more likely mistyped than meant. */
const farOff = 4;
/** A price in old pounds is a hundred times the one in new pounds (ADR-0214). */
const likelyOldPounds = 25;

/**
 * How the price of a square metre compares with the median nearby, for its owner (ADR-0246) or a moderator (ADR-0247);
 * null when it cannot be compared. A rent by the day cannot: a night costs more than the thirtieth part of a month.
 */
export function comparedWithMedian(
  price: ListingPrice, area: PublicListingArea | null, entries: PriceReportEntry[], listing: Omit<ComparedListing, "currency">, placeName: string, forModerator = false,
): { text: string; farOff: boolean } | null {
  const amount = price.rentPeriod === "Day" ? null : pricePerMeter(price, area);
  const median = comparableEntry(entries, { ...listing, currency: price.currency })?.medianPricePerSquareMeter;
  if (amount === null || !median) return null;

  const here = forModerator ? "في الإعلان" : "في إعلانك";
  const ratio = (price.rentPeriod === "Year" ? amount / 12 : amount) / median;
  if (ratio >= farOff || ratio <= 1 / farOff) {
    const oldPounds = price.currency === "SYP" && ratio >= likelyOldPounds;
    const advice = forModerator
      ? oldPounds ? "قد يكون السعر بالليرة القديمة." : ratio > 1 ? "قد يكون في السعر أو المساحة خطأ." : "قد يكون في السعر أو المساحة خطأ، أو لا يكون العرض حقيقياً."
      : `تحقق من السعر والعملة والمساحة.${oldPounds ? " هل كتبت السعر بالليرة القديمة؟ إن كان كذلك فاحذف منه صفرين." : ""}`;
    return { text: `سعر المتر ${here} ${ratio > 1 ? "أعلى" : "أقل"} بكثير من الوسيط في ${placeName}. ${advice}`, farOff: true };
  }
  const percent = Math.round(Math.abs(ratio - 1) * 100);
  return {
    text: percent < 5 ? `سعر المتر ${here} قريب من الوسيط في ${placeName}.` : `سعر المتر ${here} ${ratio > 1 ? "أعلى" : "أقل"} من الوسيط في ${placeName} بنحو ${percent}%.`,
    farOff: false,
  };
}

/**
 * The median price of a square metre among the published listings of a governorate or a district for the same kind, offer and
 * currency, e.g. "1,167 $ (من 8 إعلانات)"; empty when the report has none. Rents are reported by the month (ADR-0224).
 */
export function medianPerMeterText(entries: PriceReportEntry[], listing: ComparedListing): string {
  const entry = comparableEntry(entries, listing);
  if (!entry?.medianPricePerSquareMeter) return "";
  return `${meterAmountText(entry.medianPricePerSquareMeter, entry.currency, listing.transactionIntent)} (من ${listingCountText(entry.areaListingCount)})`;
}

/** A price of a square metre as the reports have it: rents by the month. */
export function meterAmountText(amount: number, currency: string | null, transactionIntent: string): string {
  return formatRent(rounded(amount), currency, transactionIntent === "Sell" ? null : "Month");
}

export function listingCountText(count: number): string {
  return `${formatNumber(count)} ${count % 100 >= 3 && count % 100 <= 10 ? "إعلانات" : "إعلاناً"}`;
}
