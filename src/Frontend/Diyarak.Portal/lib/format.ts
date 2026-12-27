import type { PhotoOwner } from "@/lib/photoOrder";
import { areaUnitLabels, label } from "./labels";
import type { PublicListing, PublicListingArea } from "./types";

const currencyLabels: Record<string, string> = {
  USD: "$",
  // The pound of 2026, worth 100 old ones: without "new" a price could be read a hundredfold wrong (ADR-0214).
  SYP: "ل.س جديدة",
  EUR: "€",
};

/** Formats with Western digits, which Syrian users read most reliably online. */
const numberFormat = new Intl.NumberFormat("ar-SY-u-nu-latn", { maximumFractionDigits: 2 });

export function formatNumber(value: number): string {
  return numberFormat.format(value);
}

/** Below the field for a price. */
export const newPoundHint = "السعر بالليرة يُكتب بالليرة الجديدة: احذف صفرين من السعر القديم. 100,000 قديمة = 1,000 جديدة.";

export const currencySymbol = (currency: string): string => label(currencyLabels, currency);

/** An amount with its currency symbol, e.g. "65,000 $" or "1,200,000 ل.س جديدة". */
export function formatAmount(amount: number, currency: string | null): string {
  const symbol = currency ? currencySymbol(currency) : "";
  return `${formatNumber(amount)} ${symbol}`.trim();
}

/** A number of days, e.g. "7 أيام" or "30 يوماً". */
export function formatDays(days: number): string {
  if (days === 1) return "يوم واحد";
  if (days === 2) return "يومان";
  return `${formatNumber(days)} ${days >= 3 && days <= 10 ? "أيام" : "يوماً"}`;
}

export function formatPrice(price: PublicListing["price"]): string {
  if (price.isOnRequest || price.amount === null) return "السعر عند الاتصال";
  return formatAmount(price.amount, price.currency);
}

export function formatArea(area: PublicListingArea | null): string {
  if (!area) return "";
  return `${formatNumber(area.value)} ${label(areaUnitLabels, area.unit)}`;
}

export function formatFloor(floor: number | null, buildingFloors: number | null): string {
  if (floor === null) return "";
  const name = floor === 0 ? "الطابق الأرضي" : floor < 0 ? `القبو ${formatNumber(-floor)}` : `الطابق ${formatNumber(floor)}`;
  return buildingFloors ? `${name} من ${formatNumber(buildingFloors)}` : name;
}

export function formatLocation(location: PublicListing["property"]["location"]): string {
  return [location.district, location.city].filter(Boolean).join("، ");
}

/** Maps an API photo URL to the portal's same-origin media path. */
export function photoSrc(id: string, photoId: string, owner: PhotoOwner = "listings"): string {
  return `/media/${owner}/${encodeURIComponent(id)}/photos/${encodeURIComponent(photoId)}`;
}
