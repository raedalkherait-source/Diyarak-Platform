"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import type { ActionAnswer } from "@/components/ActionForm";
import { isListingId } from "@/lib/contact";
import { errorMessage } from "@/lib/errors";
import { managementFetch } from "@/lib/managementApi";
import { refreshPublicPages } from "@/lib/publicCache";

/** Takes down everything of an account and lets it publish nothing (ADR-0310). A failure keeps the reason that was typed. */
export async function stopPublishing(userId: string, form: FormData): Promise<ActionAnswer> {
  return decide(userId, "stop", { note: String(form.get("note") ?? "") });
}

export async function allowPublishing(userId: string): Promise<ActionAnswer> {
  return decide(userId, "allow");
}

/** The stop was a mistake: its listings come back, without those that changed since (ADR-0321). */
export async function restorePublishing(userId: string): Promise<ActionAnswer> {
  return decide(userId, "allow", { restore: true }, "restore");
}

/** Whoever has the number of a stopped account is somebody else (ADR-0311). */
export async function clearNumber(userId: string): Promise<ActionAnswer> {
  return decide(userId, "clear-number");
}

async function decide(userId: string, decision: "stop" | "allow" | "clear-number", json?: { note: string } | { restore: true }, result: string = decision): Promise<ActionAnswer> {
  if (!isListingId(userId)) return { error: errorMessage("moderation.publishing.account_not_found") };

  const response = await managementFetch<null>(`/api/moderation/publishers/${userId}/${decision}`, { method: "POST", json, allowForbidden: true });
  if (!response.ok) return { error: errorMessage(response.code, response.status) };

  const page = `/admin/publishers/${userId}`;
  revalidatePath(page);
  // What was taken down leaves the search at once, and what came back is in it.
  refreshPublicPages();
  redirect(`${page}?result=${result}`);
}
