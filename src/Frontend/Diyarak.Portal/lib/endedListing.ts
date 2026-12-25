import { categoryLabels, commercialSubtypeLabels, governorateLabels, label } from "./labels";
import type { PublicListingClosure } from "./types";

/** The heading of a sold or rented listing's page, shown for 90 days (ADR-0113). */
export const endedListingTitles: Record<PublicListingClosure["reason"], string> = {
  Sold: "تم بيع هذا العقار",
  Rented: "تم تأجير هذا العقار",
};

/** All that is still said about the property, such as «شقة في دمشق». */
export function endedProperty(closure: PublicListingClosure): string {
  const kind = label(commercialSubtypeLabels, closure.commercialSubtype) || label(categoryLabels, closure.propertyCategory);
  const governorate = label(governorateLabels, closure.governorate);
  return governorate ? `${kind} في ${governorate}` : kind;
}

/** The search for listings like it that are still available. */
export function similarListingsHref(closure: PublicListingClosure): string {
  const query = new URLSearchParams({ transactionIntent: closure.transactionIntent, propertyCategory: closure.propertyCategory });
  if (closure.governorate) query.set("governorate", closure.governorate);
  return `/search?${query.toString()}`;
}

/** Until when visitors are told that the owner's listing was sold or rented; null when they are told nothing. */
export function closureShownUntil(listing: { closurePublicUntil: string | null }, now: Date): string | null {
  const until = listing.closurePublicUntil;
  return until && Date.parse(until) > now.getTime() ? until : null;
}
