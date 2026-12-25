"use server";

import { revalidatePath, revalidateTag } from "next/cache";
import { publicListingsTag } from "@/lib/api";
import { isListingId } from "@/lib/contact";
import { managementFetch } from "@/lib/managementApi";

const actions = new Set(["suspend", "keep-suspended", "reinstate", "dismiss-reports", "approve", "reject"]);
const actionsWithNote = new Set(["suspend", "keep-suspended", "reject"]);

export async function moderate(listingId: string, form: FormData): Promise<void> {
  const action = String(form.get("action") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!isListingId(listingId) || !actions.has(action)) return;
  if (actionsWithNote.has(action) && (note.length === 0 || note.length > 500)) return;

  await managementFetch(`/api/moderation/listings/${listingId}/${action}`, {
    method: "POST",
    json: actionsWithNote.has(action) ? { note } : {},
    allowForbidden: true,
  });

  revalidatePath("/admin");
  revalidatePath(`/admin/listings/${listingId}`);
  revalidatePath(`/listings/${listingId}`);
  // Approving, suspending and reinstating add a listing to search results or take it out.
  revalidateTag(publicListingsTag);
}

const agencyDecisions = new Set(["verify", "reject"]);

export async function decideAgency(agencyId: string, form: FormData): Promise<void> {
  const decision = String(form.get("decision") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!/^[0-9a-f-]{36}$/i.test(agencyId) || !agencyDecisions.has(decision)) return;
  if (decision === "reject" && (note.length === 0 || note.length > 500)) return;

  await managementFetch(`/api/moderation/agencies/${agencyId}/${decision}`, {
    method: "POST",
    json: decision === "reject" ? { note } : {},
    allowForbidden: true,
  });

  revalidatePath("/admin");
  revalidatePath(`/agencies/${agencyId}`);
  // The badge appears on every listing of the agency.
  revalidateTag(publicListingsTag);
}

const paymentDecisions = new Set(["confirm", "reject"]);

export async function decidePayment(orderId: string, form: FormData): Promise<void> {
  const decision = String(form.get("decision") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!/^[0-9a-f-]{36}$/i.test(orderId) || !paymentDecisions.has(decision)) return;
  if (decision === "reject" && (note.length === 0 || note.length > 300)) return;

  await managementFetch(`/api/moderation/payments/${orderId}/${decision}`, {
    method: "POST",
    json: decision === "reject" ? { note } : {},
    allowForbidden: true,
  });

  revalidatePath("/admin");
  // A confirmed payment changes search order and badges.
  revalidateTag(publicListingsTag);
}

export async function assignPackage(agencyId: string, form: FormData): Promise<void> {
  const listingQuota = Number(form.get("listingQuota") ?? "0");
  const durationDays = Number(form.get("durationDays") ?? "0");
  const note = String(form.get("note") ?? "").trim() || null;
  if (!/^[0-9a-f-]{36}$/i.test(agencyId)) return;
  if (!Number.isInteger(listingQuota) || listingQuota <= 0) return;
  if (!Number.isInteger(durationDays) || durationDays <= 0 || durationDays > 365) return;
  if (note && note.length > 500) return;

  await managementFetch(`/api/moderation/agencies/${agencyId}/packages`, {
    method: "POST",
    json: { listingQuota, durationDays, note },
    allowForbidden: true,
  });

  revalidatePath(`/admin/agencies/${agencyId}`);
  revalidatePath("/admin/agencies");
}

export async function revokePackage(agencyId: string, packageId: string, form: FormData): Promise<void> {
  const uuid = /^[0-9a-f-]{36}$/i;
  if (!uuid.test(agencyId) || !uuid.test(packageId) || form.get("confirm") !== "on") return;

  await managementFetch(`/api/moderation/agencies/${agencyId}/packages/${packageId}`, {
    method: "DELETE",
    allowForbidden: true,
  });

  revalidatePath(`/admin/agencies/${agencyId}`);
  revalidatePath("/admin/agencies");
}

export async function removeReview(reviewId: string, form: FormData): Promise<void> {
  const note = String(form.get("note") ?? "").trim();
  if (!/^[0-9a-f-]{36}$/i.test(reviewId) || note.length === 0 || note.length > 500) return;

  await managementFetch(`/api/moderation/reviews/${reviewId}/remove`, {
    method: "POST",
    json: { note },
    allowForbidden: true,
  });

  revalidatePath("/admin/reviews");
  // Ratings show on agency pages, contractor cards and listings of agencies.
  revalidateTag(publicListingsTag);
}

/** Keeps a reported review and dismisses its reports (ADR-0102). The review stays public as it was. */
export async function dismissReviewReports(reviewId: string): Promise<void> {
  if (!/^[0-9a-f-]{36}$/i.test(reviewId)) return;

  await managementFetch(`/api/moderation/reviews/${reviewId}/dismiss-reports`, {
    method: "POST",
    allowForbidden: true,
  });

  revalidatePath("/admin/reviews");
  revalidatePath("/admin");
}
