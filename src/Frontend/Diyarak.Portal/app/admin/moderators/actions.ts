"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { normalizeEmail } from "@/lib/email";
import { managementFetch } from "@/lib/managementApi";

const page = "/admin/moderators";

function resultOf(response: { ok: true } | { ok: false; code: string | null }, success: string): string {
  if (response.ok) return success;
  return response.code?.startsWith("moderation.moderator.") ? response.code : "failed";
}

/** Makes the account of an email address a moderator (ADR-0107). */
export async function addModerator(form: FormData): Promise<void> {
  const email = normalizeEmail(String(form.get("email") ?? ""));
  if (!email) redirect(`${page}?result=moderation.moderator.invalid_request`);

  const response = await managementFetch<null>("/api/moderation/moderators/", {
    method: "POST",
    json: { email },
    allowForbidden: true,
  });

  revalidatePath(page);
  redirect(`${page}?result=${resultOf(response, "added")}`);
}

/** Ends a moderator's role; their next request to the panel is refused. */
export async function removeModerator(userId: string, form: FormData): Promise<void> {
  if (!/^[0-9a-f-]{36}$/i.test(userId)) redirect(`${page}?result=moderation.moderator.not_found`);
  if (form.get("confirm") !== "on") redirect(`${page}?result=confirm_required`);

  const response = await managementFetch<null>(`/api/moderation/moderators/${userId}`, {
    method: "DELETE",
    allowForbidden: true,
  });

  revalidatePath(page);
  redirect(`${page}?result=${resultOf(response, "removed")}`);
}
