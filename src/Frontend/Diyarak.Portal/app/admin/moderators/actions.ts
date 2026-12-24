"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { managementFetch } from "@/lib/managementApi";
import { normalizePhone } from "@/lib/phone";

const page = "/admin/moderators";

function resultOf(response: { ok: true } | { ok: false; code: string | null }, success: string): string {
  if (response.ok) return success;
  return response.code?.startsWith("moderation.moderator.") ? response.code : "failed";
}

/** Makes the account of a phone number a moderator (ADR-0107). Accepts local numbers such as 09xxxxxxxx. */
export async function addModerator(form: FormData): Promise<void> {
  const phoneNumber = normalizePhone(String(form.get("phone") ?? ""));
  if (!phoneNumber) redirect(`${page}?result=moderation.moderator.invalid_request`);

  const response = await managementFetch<null>("/api/moderation/moderators/", {
    method: "POST",
    json: { phoneNumber },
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
