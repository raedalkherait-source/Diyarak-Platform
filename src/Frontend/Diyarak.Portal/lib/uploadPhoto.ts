import { isListingId } from "@/lib/contact";
import { errorMessage } from "@/lib/errors";
import type { PhotoUploadState } from "@/lib/listingFormStates";
import { managementFetch } from "@/lib/managementApi";

/** Sends the photo of a form post to the API, for a listing, a project or a contractor. */
export async function uploadPhoto(apiPath: string, form: FormData): Promise<PhotoUploadState> {
  const file = form.get("photo");
  if (!(file instanceof File) || file.size === 0) return { ok: false, error: "اختر صورة." };
  if (file.size > 10 * 1024 * 1024) return { ok: false, error: errorMessage("market.listing_photo.too_large") };

  // The same each time this photo is sent, so that it is added once (ADR-0146).
  const photoId = String(form.get("photoId") ?? "");
  const query = isListingId(photoId) ? `?photoId=${photoId}` : "";

  const result = await managementFetch(`${apiPath}${query}`, {
    method: "POST",
    body: Buffer.from(await file.arrayBuffer()),
    contentType: "application/octet-stream",
  });
  if (!result.ok) {
    const retry = result.status >= 500 || result.status === 429 || result.code === "market.listing_photo.concurrent_modification";
    return { ok: false, error: errorMessage(result.code, result.status), ...(retry ? { retry } : {}) };
  }
  return { ok: true };
}
