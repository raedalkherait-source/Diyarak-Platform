/** How an owner moves one photo among a listing's photos (ADR-0099). The first photo is the cover. */
export type PhotoMove = "cover" | "earlier" | "later";

/** What photos belong to, as in the addresses of the owner's pages and of the photos (ADR-0209). */
export type PhotoOwner = "listings" | "projects";

/** Where the photo buttons on the owner's page of a listing or project post: moves and deletes (ADR-0099). */
export function photoFormAction(id: string, owner: PhotoOwner = "listings"): string {
  return `/my/${owner}/${encodeURIComponent(id)}/photos`;
}

/** The photos section of the owner's page, with a notice when there is one. */
export function photosPage(id: string, notice: string | null = null, owner: PhotoOwner = "listings"): string {
  return `/my/${owner}/${id}${notice ? `?notice=${notice}` : ""}#photos`;
}

export function isPhotoMove(value: unknown): value is PhotoMove {
  return value === "cover" || value === "earlier" || value === "later";
}

/**
 * The order after moving `photoId` within `photoIds` (current order, cover first).
 * Null when the photo is no longer there, for example after it was deleted in another tab.
 */
export function movedOrder(photoIds: readonly string[], photoId: string, move: PhotoMove): string[] | null {
  const from = photoIds.indexOf(photoId);
  if (from < 0) return null;

  const to = move === "cover" ? 0 : move === "earlier" ? Math.max(0, from - 1) : Math.min(photoIds.length - 1, from + 1);
  const order = photoIds.filter((id) => id !== photoId);
  order.splice(to, 0, photoId);
  return order;
}
