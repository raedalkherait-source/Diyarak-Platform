import { governorateLabels, label } from "./labels";
import { meterAmountText, listingCountText } from "./pricePerMeter";
import type { ListingPrice } from "./types";

/** GET /api/moderation/unusual-prices (ADR-0247). Rents are compared by the month. */
export interface UnusualPrice {
  listingId: string;
  headline: string | null;
  transactionIntent: string;
  price: ListingPrice;
  since: string;
  pricePerSquareMeter: number;
  medianPricePerSquareMeter: number;
  comparedListings: number;
  governorate: string;
  /** Null when the listing was compared with the whole governorate. */
  district: string | null;
}

/** The API lists no more at once: ListUnusualPricesUseCase.Maximum. */
export const unusualPricesShown = 100;

export function unusualPriceText(item: UnusualPrice): string {
  const amount = (value: number) => meterAmountText(value, item.price.currency, item.transactionIntent);
  return `${item.pricePerSquareMeter < item.medianPricePerSquareMeter ? "أقل" : "أعلى"} بكثير من المعتاد: سعر المتر ${amount(item.pricePerSquareMeter)}، والوسيط في ${item.district ?? label(governorateLabels, item.governorate)} ${amount(item.medianPricePerSquareMeter)} (من ${listingCountText(item.comparedListings)}).`;
}
