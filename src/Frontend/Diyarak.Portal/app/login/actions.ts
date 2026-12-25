"use server";

import { redirect } from "next/navigation";
import { errorMessage } from "@/lib/errors";
import { publicPost } from "@/lib/managementApi";
import { normalizePhone, toWesternDigits } from "@/lib/phone";
import { safeNextPath } from "@/lib/redirects";
import { setSessionTokens } from "@/lib/session";
import type { SessionTokens } from "@/lib/sessionCookies";

export interface LoginState {
  step: "phone" | "code";
  phone: string;
  error?: string;
}

export async function requestCode(_state: LoginState, form: FormData): Promise<LoginState> {
  const raw = String(form.get("phone") ?? "");
  const phone = normalizePhone(raw);
  if (!phone) return { step: "phone", phone: raw, error: "أدخل رقم جوال صحيح، مثال: 0912345678" };

  const result = await publicPost("/api/auth/phone/request", { phoneNumber: phone });
  if (!result.ok) return { step: "phone", phone: raw, error: errorMessage(result.code, result.status) };

  return { step: "code", phone };
}

export async function verifyCode(state: LoginState, form: FormData): Promise<LoginState> {
  const code = toWesternDigits(String(form.get("code") ?? "")).replace(/[\s\u061c\u200e\u200f]/g, "");
  const result = await publicPost<SessionTokens>(
    "/api/auth/phone/verify",
    { phoneNumber: state.phone, code },
    { forwardUserAgent: true },
  );

  if (!result.ok) return { ...state, error: errorMessage(result.code, result.status) };

  await setSessionTokens(result.value);
  redirect(safeNextPath(String(form.get("next") ?? "")));
}
