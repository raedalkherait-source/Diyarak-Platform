/** How an owner moves one photo among a listing's photos (ADR-0099). The first photo is the cover. */
export type PhotoMove = "cover" | "earlier" | "later";

/** What photos belong to, as in the addresses of the photos and of the forms that change them (ADR-0209, ADR-0215). */
export type PhotoOwner = "listings" | "projects" | "contractors";

/** The owner's page with the photos. An account has one contractor profile, so its page has no id. */
export function ownerPage(id: string, owner: PhotoOwner): string {
  return owner === "contractors" ? "/my/contractor" : `/my/${owner}/${id}`;
}

/** Where the photo buttons on the owner's page of a listing, project or contractor post: moves and deletes (ADR-0099). */
export function photoFormAction(id: string, owner: PhotoOwner = "listings"): string {
  return `/my/${owner}/${encodeURIComponent(id)}/photos`;
}

/** The photos section of the owner's page, with a notice when there is one. */
export function photosPage(id: string, notice: string | null = null, owner: PhotoOwner = "listings"): string {
  return `${ownerPage(id, owner)}${notice ? `?notice=${notice}` : ""}#photos`;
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
