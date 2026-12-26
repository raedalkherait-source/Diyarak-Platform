import type { FormValues } from "@/lib/listingForm";

/** States of the owner's listing page forms (ADR-0100), and what each shows when its post fails. */

export interface ListingFormState {
  errors?: Record<string, string>;
  formError?: string;
  values?: FormValues;
}

export interface PublishState {
  error?: string;
}

export interface PhotoUploadState {
  ok: boolean;
  error?: string;
  /** The same photo may work the next time: nothing is wrong with the photo itself (ADR-0146). */
  retry?: boolean;
}

export interface PaymentFormState {
  status?: "error";
  message?: string;
}

export const listingFormFailed: ListingFormState = { formError: "تعذّر الحفظ. تحقق من الاتصال وحاول مجدداً." };
export const publishFailed: PublishState = { error: "تعذّر النشر. تحقق من الاتصال وحاول مجدداً." };
export const photoUploadFailed: PhotoUploadState = { ok: false, retry: true, error: "تعذّر رفع الصورة. تحقق من الاتصال وحاول مجدداً." };
export const paymentFailed: PaymentFormState = { status: "error", message: "تعذّر إرسال الطلب. تحقق من الاتصال وحاول مجدداً." };

export type ListingForm = "edit" | "property" | "publish" | "payment" | "photos/upload";

/** Where each form posts: a route handler under app/my/listings/[id]/. */
export function listingFormUrl(listingId: string, form: ListingForm): string {
  return `/my/listings/${encodeURIComponent(listingId)}/${form}`;
}
