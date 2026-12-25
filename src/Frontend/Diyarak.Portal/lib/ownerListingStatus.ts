import { isListingId } from "@/lib/contact";

const closureReasons = new Set(["Sold", "Rented", "Withdrawn"]);

/** One of the owner's status buttons, as the API call it makes and the notices it leads to. */
export interface OwnerStatusCall {
  path: string;
  json: Record<string, string>;
  success: string;
  failure: string;
}

/**
 * Maps a status form (pause, resume, close with a reason, a review request for a suspended listing,
 * withdrawing a listing from review before publication, or confirming a published listing is still
 * available) to its API call; anything else is refused.
 */
export function ownerStatusCall(listingId: string, action: string, reason: string): OwnerStatusCall | null {
  if (!isListingId(listingId)) return null;

  const base = `/api/market/listings/${listingId}`;
  switch (action) {
    case "pause":
    case "resume":
      return { path: `${base}/${action}`, json: {}, success: `status-${action}`, failure: "status-failed" };
    case "close":
      return closureReasons.has(reason)
        ? { path: `${base}/close`, json: { reason }, success: "status-close", failure: "status-failed" }
        : null;
    case "review-request":
      return { path: `${base}/review-request`, json: {}, success: "review-requested", failure: "review-request-failed" };
    case "withdraw":
      return { path: `${base}/withdraw`, json: {}, success: "withdrawn", failure: "withdraw-failed" };
    case "confirm":
      return { path: `${base}/confirm`, json: {}, success: "confirmed", failure: "confirm-failed" };
    default:
      return null;
  }
}

/**
 * Where the owner's status forms post. They are plain form posts answered with 303, so the browser
 * loads the listing page afresh (ADR-0093).
 */
export function ownerStatusFormAction(listingId: string): string {
  return `/my/listings/${encodeURIComponent(listingId)}/status`;
}
