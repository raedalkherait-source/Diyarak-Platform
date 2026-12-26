import { revalidatePath } from "next/cache";
import { isListingId } from "@/lib/contact";
import { errorMessage } from "@/lib/errors";
import { listingPage } from "@/lib/formPost";
import type { FormReply } from "@/lib/formReply";
import type { ListingFormState, PaymentFormState, PhotoUploadState, PublishState } from "@/lib/listingFormStates";
import {
  parseListingEditForm,
  parsePropertyEditForm,
  type ManagementProperty,
} from "@/lib/listingForm";
import { managementFetch } from "@/lib/managementApi";
import { refreshPublicPages } from "@/lib/publicCache";

/**
 * The forms of the owner's listing page, run by the route handlers under app/my/listings/[id]/
 * (ADR-0100). Each answers with the state its form shows, or the page to load next.
 */

const reloadMessage = "حدّث الصفحة وحاول مجدداً.";
const versionPattern = /^\d{1,10}$/;
const propertyIdPattern = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** The version the form was rendered from, sent in a hidden field. */
function versionOf(form: FormData): number | null {
  const raw = String(form.get("version") ?? "");
  return versionPattern.test(raw) ? Number(raw) : null;
}

function listingChanged(listingId: string): void {
  revalidatePath("/my");
  revalidatePath(`/my/listings/${listingId}`);
  refreshPublicPages();
}

/** Edits offer, headline, price and contact. */
export async function saveListingEdit(listingId: string, form: FormData): Promise<FormReply<ListingFormState>> {
  const version = versionOf(form);
  if (version === null) return { formError: reloadMessage };

  const parsed = parseListingEditForm(form);
  if (!parsed.ok) return { errors: parsed.errors, values: parsed.values };

  // contact: null clears the options when both boxes are unticked.
  const result = await managementFetch(`/api/market/listings/${listingId}`, {
    method: "PATCH",
    json: { version, ...parsed.edit },
  });
  if (!result.ok) return { formError: errorMessage(result.code, result.status), values: parsed.values };

  listingChanged(listingId);
  return { location: listingPage(listingId, "updated"), saved: true };
}

/**
 * Updates the property behind the listing. The stored property is re-read so fields the portal does
 * not show are preserved; the version is the one the form was rendered from, so edits made elsewhere
 * in the meantime are reported instead of overwritten.
 */
export async function savePropertyEdit(listingId: string, form: FormData): Promise<FormReply<ListingFormState>> {
  const propertyId = String(form.get("propertyId") ?? "");
  const version = versionOf(form);
  if (!propertyIdPattern.test(propertyId) || version === null) return { formError: reloadMessage };

  const current = await managementFetch<ManagementProperty>(`/api/market/properties/${propertyId}`);
  if (!current.ok) return { formError: errorMessage(current.code, current.status) };

  const parsed = parsePropertyEditForm(form, current.value);
  if (!parsed.ok) return { errors: parsed.errors, values: parsed.values };
  if (current.value.version !== version)
    return { formError: errorMessage("market.property.concurrent_modification"), values: parsed.values };

  const result = await managementFetch<ManagementProperty>(`/api/market/properties/${propertyId}`, {
    method: "PUT",
    json: parsed.replacement,
  });
  if (!result.ok) return { formError: errorMessage(result.code, result.status), values: parsed.values };

  listingChanged(listingId);
  return { location: listingPage(listingId, "property-updated"), saved: true, version: result.value.version };
}

export async function publishFromForm(listingId: string, form: FormData): Promise<FormReply<PublishState>> {
  const version = versionOf(form);
  if (version === null) return { error: reloadMessage };

  const result = await managementFetch(`/api/market/listings/${listingId}/publish`, {
    method: "POST",
    json: { version },
  });
  if (!result.ok) return { error: errorMessage(result.code, result.status) };

  listingChanged(listingId);
  // 202: the draft waits for a moderator instead (ADR-0108).
  return { location: listingPage(listingId, result.status === 202 ? "submitted" : "published") };
}

/** One photo per post; the page loads afresh after the last one (see PhotoUploader). */
export async function uploadFromForm(listingId: string, form: FormData): Promise<FormReply<PhotoUploadState>> {
  const file = form.get("photo");
  if (!(file instanceof File) || file.size === 0) return { ok: false, error: "اختر صورة." };
  if (file.size > 10 * 1024 * 1024) return { ok: false, error: errorMessage("market.listing_photo.too_large") };

  // The same each time this photo is sent, so that it is added once (ADR-0146).
  const photoId = String(form.get("photoId") ?? "");
  const query = isListingId(photoId) ? `?photoId=${photoId}` : "";

  const result = await managementFetch(`/api/market/listings/${listingId}/photos${query}`, {
    method: "POST",
    body: Buffer.from(await file.arrayBuffer()),
    contentType: "application/octet-stream",
  });
  if (!result.ok) {
    const retry = result.status >= 500 || result.status === 429 || result.code === "market.listing_photo.concurrent_modification";
    return { ok: false, error: errorMessage(result.code, result.status), ...(retry ? { retry } : {}) };
  }

  listingChanged(listingId);
  return { ok: true };
}

const paymentMessages: Record<string, string> = {
  "market.payment.invalid_request": "تحقق من رقم العملية (بين 3 و 60 حرفاً).",
  "market.payment.not_offered": "طريقة الدفع أو الباقة غير متاحة حالياً.",
  "market.payment.listing_not_published": "يمكن تمييز الإعلانات المنشورة فقط.",
  "market.payment.pending_exists": "لديك طلب دفع قيد المراجعة لهذا الإعلان.",
};

/** Submits a manual payment (bank transfer or mobile wallet) for a featured period. */
export async function orderFromForm(listingId: string, form: FormData): Promise<FormReply<PaymentFormState>> {
  const product = String(form.get("product") ?? "");
  const method = String(form.get("method") ?? "");
  const reference = String(form.get("reference") ?? "").trim();

  const result = await managementFetch("/api/market/payments/orders", {
    method: "POST",
    json: { listingId, product, method, reference },
  });
  if (!result.ok) return { status: "error", message: paymentMessages[result.code ?? ""] ?? errorMessage(result.code, result.status) };

  revalidatePath(`/my/listings/${listingId}`);
  return { location: listingPage(listingId, "payment-submitted") };
}
