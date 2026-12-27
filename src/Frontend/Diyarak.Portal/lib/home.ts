import { toApiQuery } from "./search";
import type { PublicListing } from "./types";

export const featuredCount = 4;
export const latestCount = 8;

/** Only the featured listings, or the newest of all, wherever the featured ones stand (ADR-0213). */
export function homeQuery(featured: "only" | "mixed", count: number): URLSearchParams {
  const query = toApiQuery({}, count);
  query.set("featured", featured);
  return query;
}

/** The newest listings, without those that already stand above them as featured. */
export function latestBeside(newest: PublicListing[], featured: PublicListing[]): PublicListing[] {
  const shown = new Set(featured.map((listing) => listing.listingId));
  return newest.filter((listing) => !shown.has(listing.listingId)).slice(0, latestCount);
}
