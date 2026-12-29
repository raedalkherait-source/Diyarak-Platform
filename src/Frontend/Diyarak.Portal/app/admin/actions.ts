"use server";

import { revalidatePath } from "next/cache";
import type { ActionAnswer } from "@/components/ActionForm";
import { errorMessage } from "@/lib/errors";
import { isListingId } from "@/lib/contact";
import { managementFetch } from "@/lib/managementApi";
import { refreshPublicPages } from "@/lib/publicCache";
import { typedNumber } from "@/lib/typedNumber";

const outdated: ActionAnswer = { error: "حدّث الصفحة وحاول مجدداً." };
const noteMissing: ActionAnswer = { error: "اكتب السبب أولاً." };

/** The page stays as it is after a failure: with a refresh, the item could leave the list with its message. */
function failure(result: { status: number; code: string | null }): ActionAnswer {
  return { error: result.status === 403 ? "لم يعد حسابك مشرفاً." : errorMessage(result.code, result.status) };
}

const actions = new Set(["suspend", "keep-suspended", "reinstate", "dismiss-reports", "approve", "reject"]);
const actionsWithNote = new Set(["suspend", "keep-suspended", "reject"]);

export async function moderate(listingId: string, form: FormData): Promise<ActionAnswer> {
  const action = String(form.get("action") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!isListingId(listingId) || !actions.has(action)) return outdated;
  if (actionsWithNote.has(action) && (note.length === 0 || note.length > 500)) return noteMissing;

  const result = await managementFetch(`/api/moderation/listings/${listingId}/${action}`, {
    method: "POST",
    json: actionsWithNote.has(action) ? { note } : form.has("featuredTime") ? { returnFeaturedTime: form.has("returnFeaturedTime") } : {},
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin");
  revalidatePath(`/admin/listings/${listingId}`);
  // Approving, suspending and reinstating add a listing to search results or take it out.
  refreshPublicPages();
  return {};
}

/** Leaves a listing as its owner changed it, up to the change that the moderator was shown (ADR-0204). */
export async function acceptChanges(listingId: string, lastAt: string): Promise<ActionAnswer> {
  if (!isListingId(listingId) || typeof lastAt !== "string" || Number.isNaN(Date.parse(lastAt))) return outdated;

  const result = await managementFetch(`/api/moderation/listings/${listingId}/accept-changes`, {
    method: "POST",
    json: { lastAt },
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin");
  revalidatePath(`/admin/listings/${listingId}`);
  return {};
}

/** Leaves an unusual price as the moderator was shown it, until it changes (ADR-0272). */
export async function acceptPrice(listingId: string, transactionIntent: string, currency: string, pricePerSquareMeter: number): Promise<ActionAnswer> {
  if (!isListingId(listingId) || typeof pricePerSquareMeter !== "number") return outdated;
  const result = await managementFetch(`/api/moderation/unusual-prices/${listingId}/accept`, {
    method: "POST",
    json: { transactionIntent, currency, pricePerSquareMeter },
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin/prices");
  revalidatePath("/admin");
  revalidatePath(`/admin/listings/${listingId}`);
  return {};
}

/** Closes a message from the contact page, which deletes it (ADR-0206). */
export async function closeMessage(messageId: string): Promise<ActionAnswer> {
  if (!isListingId(messageId)) return outdated;
  const result = await managementFetch(`/api/moderation/messages/${messageId}/close`, { method: "POST", json: {}, allowForbidden: true });
  if (!result.ok) return failure(result);
  revalidatePath("/admin/messages");
  revalidatePath("/admin");
  return {};
}

/** Leaves a project or a contractor's profile as its owner changed it after publication (ADR-0208). */
export async function acceptProfileChanges(kind: "projects" | "contractors", id: string, lastAt: string): Promise<ActionAnswer> {
  if (!["projects", "contractors"].includes(kind) || !isListingId(id) || typeof lastAt !== "string" || Number.isNaN(Date.parse(lastAt))) return outdated;
  const result = await managementFetch(`/api/moderation/${kind}/${id}/accept-changes`, { method: "POST", json: { lastAt }, allowForbidden: true });
  if (!result.ok) return failure(result);
  revalidatePath(`/admin/${kind}`);
  revalidatePath("/admin");
  return {};
}

const agencyDecisions = new Set(["verify", "reject"]);

export async function decideAgency(agencyId: string, form: FormData): Promise<ActionAnswer> {
  const decision = String(form.get("decision") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!/^[0-9a-f-]{36}$/i.test(agencyId) || !agencyDecisions.has(decision)) return outdated;
  if (decision === "reject" && (note.length === 0 || note.length > 500)) return noteMissing;

  const result = await managementFetch(`/api/moderation/agencies/${agencyId}/${decision}`, {
    method: "POST",
    json: decision === "reject" ? { note } : {},
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin");
  // The badge appears on every listing of the agency.
  refreshPublicPages();
  return {};
}

const paymentDecisions = new Set(["confirm", "reject"]);

export async function decidePayment(orderId: string, form: FormData): Promise<ActionAnswer> {
  const decision = String(form.get("decision") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!/^[0-9a-f-]{36}$/i.test(orderId) || !paymentDecisions.has(decision)) return outdated;
  if (decision === "reject" && (note.length === 0 || note.length > 300)) return noteMissing;

  const result = await managementFetch(`/api/moderation/payments/${orderId}/${decision}`, {
    method: "POST",
    json: decision === "reject" ? { note } : {},
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin");
  // A confirmed payment changes search order and badges.
  refreshPublicPages();
  return {};
}

/** The page chooses the id each time it is shown, so that sending the form again adds nothing (ADR-0147). */
export async function assignPackage(agencyId: string, packageId: string, form: FormData): Promise<ActionAnswer> {
  const listingQuota = Number(typedNumber(String(form.get("listingQuota") ?? "")) ?? NaN);
  const durationDays = Number(typedNumber(String(form.get("durationDays") ?? "")) ?? NaN);
  const note = String(form.get("note") ?? "").trim() || null;
  if (!isListingId(agencyId) || !isListingId(packageId)) return outdated;
  if (!Number.isInteger(listingQuota) || listingQuota <= 0) return { error: "اكتب عدد الإعلانات رقماً صحيحاً أكبر من صفر." };
  if (!Number.isInteger(durationDays) || durationDays <= 0 || durationDays > 365) return { error: "اكتب المدة رقماً بين 1 و365." };
  if (note && note.length > 500) return outdated;

  const result = await managementFetch(`/api/moderation/agencies/${agencyId}/packages`, {
    method: "POST",
    json: { listingQuota, durationDays, note, packageId },
    allowForbidden: true,
  });
  // An earlier attempt did add it, and only its answer was lost: show it in the list.
  if (!result.ok && result.code !== "market.agency_package.identifier_taken") return failure(result);
  revalidatePath(`/admin/agencies/${agencyId}`);
  revalidatePath("/admin/agencies");
  if (!result.ok) return failure(result);
  return {};
}

export async function revokePackage(agencyId: string, packageId: string, form: FormData): Promise<ActionAnswer> {
  const uuid = /^[0-9a-f-]{36}$/i;
  if (!uuid.test(agencyId) || !uuid.test(packageId) || form.get("confirm") !== "on") return outdated;

  const result = await managementFetch(`/api/moderation/agencies/${agencyId}/packages/${packageId}`, {
    method: "DELETE",
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath(`/admin/agencies/${agencyId}`);
  revalidatePath("/admin/agencies");
  return {};
}

export async function removeReview(reviewId: string, form: FormData): Promise<ActionAnswer> {
  return removeFromReview(reviewId, "remove", form);
}

/** Deletes what the owner answered, and keeps the review (ADR-0256). */
export async function removeReviewReply(reviewId: string, form: FormData): Promise<ActionAnswer> {
  return removeFromReview(reviewId, "remove-reply", form);
}

async function removeFromReview(reviewId: string, what: "remove" | "remove-reply", form: FormData): Promise<ActionAnswer> {
  const note = String(form.get("note") ?? "").trim();
  if (!/^[0-9a-f-]{36}$/i.test(reviewId) || note.length === 0 || note.length > 500) return noteMissing;

  const result = await managementFetch(`/api/moderation/reviews/${reviewId}/${what}`, {
    method: "POST",
    json: { note },
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin/reviews");
  // Ratings show on agency pages, contractor cards and listings of agencies.
  refreshPublicPages();
  return {};
}

/** Keeps a reported review and dismisses its reports (ADR-0102). The review stays public as it was. */
export async function dismissReviewReports(reviewId: string): Promise<ActionAnswer> {
  if (!/^[0-9a-f-]{36}$/i.test(reviewId)) return outdated;

  const result = await managementFetch(`/api/moderation/reviews/${reviewId}/dismiss-reports`, {
    method: "POST",
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin/reviews");
  revalidatePath("/admin");
  return {};
}

const projectDecisions = new Set(["approve", "reject", "suspend", "keep-suspended", "reinstate", "dismiss-reports"]);
const projectDecisionsWithNote = new Set(["reject", "suspend", "keep-suspended"]);

/** Takes a project down with a reason, publishes it again, or dismisses its reports (ADR-0191). */
export async function moderateProject(projectId: string, form: FormData): Promise<ActionAnswer> {
  const action = String(form.get("action") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!isListingId(projectId) || !projectDecisions.has(action)) return outdated;
  if (projectDecisionsWithNote.has(action) && (note.length === 0 || note.length > 500)) return noteMissing;

  const result = await managementFetch(`/api/moderation/projects/${projectId}/${action}`, {
    method: "POST",
    json: projectDecisionsWithNote.has(action) ? { note } : {},
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin/projects");
  revalidatePath("/admin");
  refreshPublicPages();
  return {};
}

const contractorDecisions = new Set(["approve", "reject", "suspend", "keep-suspended", "reinstate", "dismiss-reports"]);
const contractorDecisionsWithNote = new Set(["reject", "suspend", "keep-suspended"]);

/** Decides on the first publication of a contractor's profile (ADR-0202), takes it down or keeps it down with a reason, publishes it again, or dismisses its reports (ADR-0194). */
export async function moderateContractor(contractorId: string, form: FormData): Promise<ActionAnswer> {
  const action = String(form.get("action") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!isListingId(contractorId) || !contractorDecisions.has(action)) return outdated;
  const needsNote = contractorDecisionsWithNote.has(action);
  if (needsNote && (note.length === 0 || note.length > 500)) return noteMissing;

  const result = await managementFetch(`/api/moderation/contractors/${contractorId}/${action}`, {
    method: "POST",
    json: needsNote ? { note } : {},
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin/contractors");
  revalidatePath("/admin");
  refreshPublicPages();
  return {};
}

const agencyModerationDecisions = new Set(["approve", "suspend", "keep-suspended", "reinstate", "dismiss-reports"]);

/** Agrees with the new name of an agency (ADR-0203), takes it down or keeps it down with a reason, shows it again, or dismisses its reports (ADR-0196). */
export async function moderateAgency(agencyId: string, form: FormData): Promise<ActionAnswer> {
  const action = String(form.get("action") ?? "");
  const note = String(form.get("note") ?? "").trim();
  if (!isListingId(agencyId) || !agencyModerationDecisions.has(action)) return outdated;
  const needsNote = action === "suspend" || action === "keep-suspended";
  if (needsNote && (note.length === 0 || note.length > 500)) return noteMissing;

  const result = await managementFetch(`/api/moderation/agencies/${agencyId}/${action}`, {
    method: "POST",
    json: needsNote ? { note } : {},
    allowForbidden: true,
  });
  if (!result.ok) return failure(result);
  revalidatePath("/admin/agencies/reports");
  revalidatePath(`/admin/agencies/${agencyId}`);
  revalidatePath("/admin");
  refreshPublicPages();
  return {};
}
