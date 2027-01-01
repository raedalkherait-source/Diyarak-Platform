"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import type { ActionAnswer } from "@/components/ActionForm";
import { isListingId } from "@/lib/contact";
import { errorMessage } from "@/lib/errors";
import { managementFetch } from "@/lib/managementApi";

/** Takes down everything of an account and lets it publish nothing (ADR-0310). A failure keeps the reason that was typed. */
export async function stopPublishing(userId: string, form: FormData): Promise<ActionAnswer> {
  return decide(userId, "stop", { note: String(form.get("note") ?? "") });
}

export async function allowPublishing(userId: string): Promise<ActionAnswer> {
  return decide(userId, "allow");
}

/** Whoever has the number of a stopped account is somebody else (ADR-0311). */
export async function clearNumber(userId: string): Promise<ActionAnswer> {
  return decide(userId, "clear-number");
}

async function decide(userId: string, decision: "stop" | "allow" | "clear-number", json?: { note: string }): Promise<ActionAnswer> {
  if (!isListingId(userId)) return { error: errorMessage("moderation.publishing.account_not_found") };

  const response = await managementFetch<null>(`/api/moderation/publishers/${userId}/${decision}`, { method: "POST", json, allowForbidden: true });
  if (!response.ok) return { error: errorMessage(response.code, response.status) };

  const page = `/admin/publishers/${userId}`;
  revalidatePath(page);
  redirect(`${page}?result=${decision}`);
}
