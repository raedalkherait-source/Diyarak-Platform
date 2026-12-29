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

const rentPeriods: Record<string, string> = { Month: "شهرياً", Year: "سنوياً", Day: "يومياً" };

/** An amount and, for a rent, what it is paid for, e.g. "300 $ شهرياً" (ADR-0224). */
export function formatRent(amount: number, currency: string | null, rentPeriod: string | null): string {
  return [formatAmount(amount, currency), rentPeriod && rentPeriods[rentPeriod]].filter(Boolean).join(" ");
}

/** A number of days, e.g. "7 أيام" or "30 يوماً". */
export function formatDays(days: number): string {
  if (days === 1) return "يوم واحد";
  if (days === 2) return "يومان";
  return `${formatNumber(days)} ${days >= 3 && days <= 10 ? "أيام" : "يوماً"}`;
}

/** From two days up in whole days, as "at least that much"; below in hours. */
export function formatHours(hours: number): string {
  if (hours >= 48) return formatDays(Math.floor(hours / 24));
  if (hours === 1) return "ساعة واحدة";
  if (hours === 2) return "ساعتان";
  return `${formatNumber(hours)} ${hours >= 3 && hours <= 10 ? "ساعات" : "ساعة"}`;
}

export function formatPrice(price: PublicListing["price"]): string {
  if (price.isOnRequest || price.amount === null) return "السعر عند الاتصال";
  return formatRent(price.amount, price.currency, price.rentPeriod);
}

/** Said beside the price itself (ADR-0242). */
export const negotiableText = (price: PublicListing["price"]): string =>
  price.isNegotiable && !price.isOnRequest ? "قابل للتفاوض" : "";

export function formatArea(area: PublicListingArea | null): string {
  if (!area) return "";
  return `${formatNumber(area.value)} ${label(areaUnitLabels, area.unit)}`;
}

export function formatFloor(floor: number | null, buildingFloors: number | null): string {
  if (floor === null) return "";
  const name = floor === 0 ? "الطابق الأرضي" : floor < 0 ? `القبو ${formatNumber(-floor)}` : `الطابق ${formatNumber(floor)}`;
  return buildingFloors ? `${name} من ${formatNumber(buildingFloors)}` : name;
}

export function formatLocation(location: Pick<PublicListing["property"]["location"], "district" | "city"> & Partial<PublicListing["property"]["location"]>): string {
  return [location.district, location.city].filter(Boolean).join("، ");
}

/** Maps an API photo URL to the portal's same-origin media path. */
export function photoSrc(id: string, photoId: string, owner: PhotoOwner = "listings"): string {
  return `/media/${owner}/${encodeURIComponent(id)}/photos/${encodeURIComponent(photoId)}`;
}
