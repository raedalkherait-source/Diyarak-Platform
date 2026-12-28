import { revalidatePath } from "next/cache";
import type { NextRequest } from "next/server";
import { isListingId } from "@/lib/contact";
import { isSameSiteFormPost, noStore, redirectTarget, seeOther } from "@/lib/formPost";
import { managementFetch, type ManagementPhoto } from "@/lib/managementApi";
import { isPhotoMove, movedOrder, ownerPage, photosPage, type PhotoMove, type PhotoOwner } from "@/lib/photoOrder";
import { refreshPublicPages } from "@/lib/publicCache";
import { getSessionToken } from "@/lib/session";

const api = {
  listings: (id: string) => `/api/market/listings/${id}/photos`,
  projects: (id: string) => `/api/market/offplan/${id}/photos`,
  contractors: (id: string) => `/api/market/contractor/${id}/photos`,
};

/** Where to go when the address has no usable id. */
const home = { listings: "/my", projects: "/my/projects", contractors: "/my/contractor" };

/**
 * The photo buttons on the owner's page of a listing, project or contractor: move a photo to the cover, one place earlier or
 * one place later, or delete it (ADR-0099). Like the status buttons (ADR-0093) they are plain form
 * posts answered with 303 to the photos section, so the browser loads the result as a new page. As
 * server actions the change was saved, but on published listings the browser often kept showing the
 * old photos until a reload.
 */
export async function postPhotoButton(owner: PhotoOwner, request: NextRequest, id: string): Promise<Response> {
  if (!isSameSiteFormPost(request)) return new Response(null, { status: 403, headers: noStore });
  if (!isListingId(id)) return seeOther(home[owner]);
  if (!(await getSessionToken())) return seeOther(`/login?next=${encodeURIComponent(photosPage(id, null, owner))}`);

  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return seeOther(photosPage(id, null, owner));
  }

  const photoId = String(form.get("photo") ?? "");
  const action = String(form.get("action") ?? "");
  if (!isListingId(photoId) || !(action === "delete" || isPhotoMove(action))) return seeOther(photosPage(id, "photo-failed", owner));

  let notice: string | null;
  try {
    notice = action === "delete" ? await deletePhoto(owner, id, photoId) : await movePhoto(owner, id, photoId, action);
  } catch (error) {
    // An expired session makes managementFetch redirect to the login page.
    const target = redirectTarget(error);
    if (target) return seeOther(target);
    throw error;
  }
  return seeOther(photosPage(id, notice, owner));
}

/**
 * A signed-out post is sent to the login page with this path as its next page; after signing in
 * the owner comes back here with a GET, so it opens the photos again.
 */
export function backToPhotos(owner: PhotoOwner, id: string): Response {
  return seeOther(isListingId(id) ? photosPage(id, null, owner) : home[owner]);
}

/**
 * Works out the new order from the photos as they are now, so a page opened earlier cannot undo
 * changes made elsewhere. Returns the notice to show, or null when there is nothing to say.
 */
async function movePhoto(owner: PhotoOwner, id: string, photoId: string, move: PhotoMove): Promise<string | null> {
  const current = await managementFetch<{ items: ManagementPhoto[] }>(api[owner](id));
  if (!current.ok) return "photo-failed";

  const ids = current.value.items.map((photo) => photo.photoId);
  const order = movedOrder(ids, photoId, move);
  if (!order) return "photo-outdated";
  if (order.every((photo, index) => photo === ids[index])) return null;

  const result = await managementFetch(`${api[owner](id)}/order`, {
    method: "PUT",
    json: { photoIds: order },
  });
  if (!result.ok) return result.code === "market.listing_photo.order_outdated" ? "photo-outdated" : "photo-failed";

  photosChanged(owner, id);
  return null;
}

async function deletePhoto(owner: PhotoOwner, id: string, photoId: string): Promise<string | null> {
  const result = await managementFetch(`${api[owner](id)}/${photoId}`, { method: "DELETE" });
  // Already gone, for example deleted in another tab: show the photos as they are now.
  if (!result.ok && result.status !== 404) return "photo-failed";

  photosChanged(owner, id);
  return null;
}

/** The cover shows on the public page and in search results. */
export function photosChanged(owner: PhotoOwner, id: string): void {
  revalidatePath(ownerPage(id, owner));
  if (owner === "projects") revalidatePath("/my/projects");
  refreshPublicPages();
}
