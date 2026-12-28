import { getPriceReport, orNull, type PriceReportEntry } from "./api";
import { governorateLabels, label } from "./labels";
import type { ManagementProperty } from "./listingForm";
import { reportedDistrict } from "./placeName";
import { comparedWithMedian, medianPerMeterText, pricePerMeter } from "./pricePerMeter";
import type { ListingPrice } from "./types";

export interface PricedListing {
  price: ListingPrice | null;
  transactionIntent: string | null | undefined;
  property: Pick<ManagementProperty, "category" | "livingArea"> & { address: Pick<ManagementProperty["address"], "governorate" | "district"> };
}

/** The entries of the price reports: of all governorates under "", and of the districts of each one that was asked for. */
export type PriceReports = ReadonlyMap<string, PriceReportEntry[]>;

const comparable = ({ price, transactionIntent, property }: PricedListing): boolean =>
  price !== null && pricePerMeter(price, property.livingArea) !== null && Boolean(property.address.governorate && transactionIntent);

/** Loads each report once that these listings can be compared with; none when none of them can. */
export async function loadPriceReports(listings: PricedListing[], load = (governorate?: string) => orNull(getPriceReport(governorate))): Promise<PriceReports> {
  const places = listings.filter(comparable).map(({ property }) => property.address);
  if (places.length === 0) return new Map();
  const governorates = [...new Set(["", ...places.flatMap(({ governorate, district }) => (district ? [governorate!] : []))])];
  return new Map(await Promise.all(governorates.map(async (governorate) =>
    [governorate, (await load(governorate || undefined))?.entries ?? []] as const)));
}

/** How the price compares with the median in the district and in the governorate, the district first: prices differ widely within a governorate (ADR-0235). */
export function comparedNearby(listing: PricedListing, reports: PriceReports, forModerator = false) {
  if (!comparable(listing)) return [];
  const { price, transactionIntent, property: { category, livingArea, address: { governorate, district } } } = listing;
  const districts = reports.get(governorate!) ?? [];
  return [
    { name: district ?? "", entries: districts, place: reportedDistrict(districts, district) },
    { name: label(governorateLabels, governorate!), entries: reports.get("") ?? [], place: governorate },
  ].flatMap(({ name, entries, place }) => {
    const compared = { place, category, transactionIntent: transactionIntent! };
    const comparison = comparedWithMedian(price!, livingArea, entries, compared, name, forModerator);
    return comparison ? [{ name, median: medianPerMeterText(entries, { ...compared, currency: price!.currency }), comparison }] : [];
  });
}

/** What to say about a price that is far off; empty when it is not, or cannot be compared (ADR-0249). */
export function farOffPriceText(listing: PricedListing, reports: PriceReports): string {
  const nearest = comparedNearby(listing, reports)[0]?.comparison;
  return nearest?.farOff ? nearest.text : "";
}
