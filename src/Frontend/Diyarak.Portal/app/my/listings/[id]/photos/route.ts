import { revalidatePath, revalidateTag } from "next/cache";
import type { NextRequest } from "next/server";
import { publicListingsTag } from "@/lib/api";
import { isListingId } from "@/lib/contact";
import { isSameSiteFormPost, noStore, redirectTarget, seeOther } from "@/lib/formPost";
import { managementFetch, type ManagementPhoto } from "@/lib/managementApi";
import { isPhotoMove, movedOrder, photosPage, type PhotoMove } from "@/lib/photoOrder";
import { getSessionToken } from "@/lib/session";

/**
 * The photo buttons on the owner's listing page: move a photo to the cover, one place earlier or
 * one place later, or delete it (ADR-0099). Like the status buttons (ADR-0093) they are plain form
 * posts answered with 303 to the photos section, so the browser loads the result as a new page. As
 * server actions the change was saved, but on published listings the browser often kept showing the
 * old photos until a reload.
 */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  if (!isSameSiteFormPost(request)) return new Response(null, { status: 403, headers: noStore });
  if (!isListingId(id)) return seeOther("/my");
  if (!(await getSessionToken())) return seeOther("/login");

  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return seeOther(photosPage(id));
  }

  const photoId = String(form.get("photo") ?? "");
  const action = String(form.get("action") ?? "");
  if (!isListingId(photoId) || !(action === "delete" || isPhotoMove(action))) return seeOther(photosPage(id, "photo-failed"));

  let notice: string | null;
  try {
    notice = action === "delete" ? await deletePhoto(id, photoId) : await movePhoto(id, photoId, action);
  } catch (error) {
    // An expired session makes managementFetch redirect to the login page.
    const target = redirectTarget(error);
    if (target) return seeOther(target);
    throw error;
  }
  return seeOther(photosPage(id, notice));
}

/**
 * A signed-out post is sent to the login page with this path as its next page; after signing in
 * the owner comes back here with a GET, so it opens the photos again.
 */
export async function GET(_request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return seeOther(isListingId(id) ? photosPage(id) : "/my");
}

/**
 * Works out the new order from the photos as they are now, so a page opened earlier cannot undo
 * changes made elsewhere. Returns the notice to show, or null when there is nothing to say.
 */
async function movePhoto(listingId: string, photoId: string, move: PhotoMove): Promise<string | null> {
  const current = await managementFetch<{ items: ManagementPhoto[] }>(`/api/market/listings/${listingId}/photos`);
  if (!current.ok) return "photo-failed";

  const ids = current.value.items.map((photo) => photo.photoId);
  const order = movedOrder(ids, photoId, move);
  if (!order) return "photo-outdated";
  if (order.every((photo, index) => photo === ids[index])) return null;

  const result = await managementFetch(`/api/market/listings/${listingId}/photos/order`, {
    method: "PUT",
    json: { photoIds: order },
  });
  if (!result.ok) return result.code === "market.listing_photo.order_outdated" ? "photo-outdated" : "photo-failed";

  photosChanged(listingId);
  return null;
}

async function deletePhoto(listingId: string, photoId: string): Promise<string | null> {
  const result = await managementFetch(`/api/market/listings/${listingId}/photos/${photoId}`, { method: "DELETE" });
  // Already gone, for example deleted in another tab: show the photos as they are now.
  if (!result.ok && result.status !== 404) return "photo-failed";

  photosChanged(listingId);
  return null;
}

/** The cover shows on the public page and in search results. */
function photosChanged(listingId: string): void {
  revalidatePath(`/my/listings/${listingId}`);
  revalidatePath(`/listings/${listingId}`);
  revalidateTag(publicListingsTag);
}
