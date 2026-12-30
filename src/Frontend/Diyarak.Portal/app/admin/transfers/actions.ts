"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import type { ActionAnswer } from "@/components/ActionForm";
import { normalizeEmail } from "@/lib/email";
import { errorMessage } from "@/lib/errors";
import { managementFetch } from "@/lib/managementApi";

const page = "/admin/transfers";

/** Lets another address open an account after a week (ADR-0270). A failure keeps what was typed. */
export async function startTransfer(form: FormData): Promise<ActionAnswer> {
  const [oldEmail, newEmail] = [normalizeEmail(String(form.get("oldEmail") ?? "")), normalizeEmail(String(form.get("newEmail") ?? ""))];
  if (!oldEmail || !newEmail) return { error: errorMessage("moderation.transfer.invalid_request") };

  const response = await managementFetch<null>("/api/moderation/transfers/", {
    method: "POST",
    json: { oldEmail, newEmail, reason: String(form.get("reason") ?? "") },
    allowForbidden: true,
  });
  if (!response.ok) return { error: errorMessage(response.code, response.status) };

  revalidatePath(page);
  redirect(`${page}?result=started`);
}

export async function stopTransfer(userId: string): Promise<ActionAnswer> {
  if (!/^[0-9a-f-]{36}$/i.test(userId)) return { error: errorMessage("moderation.transfer.not_found") };
  const response = await managementFetch<null>(`/api/moderation/transfers/${userId}`, { method: "DELETE", allowForbidden: true });
  if (!response.ok) return { error: errorMessage(response.code, response.status) };

  revalidatePath(page);
  redirect(`${page}?result=stopped`);
}
