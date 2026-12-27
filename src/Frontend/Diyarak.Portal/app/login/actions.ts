"use server";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { errorMessage } from "@/lib/errors";
import { publicPost } from "@/lib/managementApi";
import { normalizePhone, toWesternDigits } from "@/lib/phone";
import { safeNextPath } from "@/lib/redirects";
import { setSessionTokens } from "@/lib/session";
import { codeLifetimeMs, codePhoneCookie, cookieOptions, type SessionTokens } from "@/lib/sessionCookies";

export interface LoginState {
  step: "phone" | "code";
  phone: string;
  error?: string;
}

export async function requestCode(state: LoginState, form: FormData): Promise<LoginState> {
  // The number stays correctable without waiting for the code to run out.
  if (form.get("intent") === "change") {
    (await cookies()).delete(codePhoneCookie);
    return { step: "phone", phone: state.phone };
  }

  const raw = String(form.get("phone") ?? "");
  const phone = normalizePhone(raw);
  if (!phone) return { step: "phone", phone: raw, error: "أدخل رقم جوال صحيح، مثال: 0912345678" };

  const result = await publicPost("/api/auth/phone/request", { phoneNumber: phone });
  // The code that came before may still work, so its field stays.
  if (!result.ok) return { step: state.step, phone: state.step === "code" ? phone : raw, error: errorMessage(result.code, result.status) };

  // Phones load the page again when somebody comes back from their messages (ADR-0175).
  (await cookies()).set(codePhoneCookie, phone, cookieOptions(new Date(Date.now() + codeLifetimeMs)));
  return { step: "code", phone };
}

export async function verifyCode(state: LoginState, form: FormData): Promise<LoginState> {
  const typed = toWesternDigits(String(form.get("code") ?? "")).replace(/[\s\u061c\u200e\u200f]/g, "");
  // Somebody may paste the whole message.
  const code = /(?<!\d)\d{6}(?!\d)/.exec(typed)?.[0] ?? typed.slice(0, 20);
  const result = await publicPost<SessionTokens>(
    "/api/auth/phone/verify",
    { phoneNumber: state.phone, code },
    { forwardUserAgent: true },
  );

  if (!result.ok) return { ...state, error: errorMessage(result.code, result.status) };

  await setSessionTokens(result.value);
  (await cookies()).delete(codePhoneCookie);
  redirect(safeNextPath(String(form.get("next") ?? "")));
}
