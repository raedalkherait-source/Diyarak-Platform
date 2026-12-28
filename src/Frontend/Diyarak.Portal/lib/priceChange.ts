import { formatPrice } from "./format";
import type { ListingPrice } from "./types";

/**
 * How the price of a saved listing has changed, in words. Only two amounts in one currency, and for rents for
 * the same period, are called lower or higher (ADR-0226).
 */
export function priceChange(saved: ListingPrice, now: ListingPrice): { text: string; lower: boolean } {
  const comparable = !now.isOnRequest && saved.amount !== null && now.amount !== null &&
    saved.currency === now.currency && saved.rentPeriod === now.rentPeriod;
  const difference = comparable ? now.amount! - saved.amount! : 0;
  const change = difference < 0 ? "انخفض السعر" : difference > 0 ? "ارتفع السعر" : "تغيّر السعر";
  return { text: `${change}، وكان ${formatPrice(saved)} عندما حفظته`, lower: difference < 0 };
}
