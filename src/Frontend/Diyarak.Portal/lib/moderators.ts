import { errorMessage } from "@/lib/errors";

export interface AddedModerator {
  userId: string;
  phoneNumber: string | null;
  addedAt: string;
}

export interface ModeratorList {
  configured: string[];
  added: AddedModerator[];
}

/** What the moderators page shows after a form, from its `result` parameter; unknown values show nothing. */
export function moderatorNotice(result: string | undefined): { ok: boolean; text: string } | null {
  if (!result) return null;
  if (result === "added") return { ok: true, text: "أُضيف المشرف، ويستطيع فتح لوحة المراجعة الآن." };
  if (result === "removed") return { ok: true, text: "أُزيل المشرف، ولم يعد يستطيع فتح لوحة المراجعة." };
  if (result.startsWith("moderation.moderator.") || result === "confirm_required") return { ok: false, text: errorMessage(result) };
  if (result === "failed") return { ok: false, text: errorMessage(null) };
  return null;
}
