"use server";

import { cookies } from "next/headers";
import { redirect } from "next/navigation";
import { emailInvalid, emailToUse, normalizeEmail } from "@/lib/email";
import { errorMessage } from "@/lib/errors";
import { publicPost } from "@/lib/managementApi";
import { typedCode } from "@/lib/phone";
import { safeNextPath } from "@/lib/redirects";
import { setSessionTokens } from "@/lib/session";
import { codeLifetimeMs, codeEmailCookie, cookieOptions, type SessionTokens } from "@/lib/sessionCookies";

export interface LoginState {
  step: "email" | "code";
  email: string;
  /** What was probably meant instead. */
  suggestion?: string;
  error?: string;
}

export async function requestCode(state: LoginState, form: FormData): Promise<LoginState> {
  // The address stays correctable without waiting for the code to run out.
  if (form.get("intent") === "change") {
    (await cookies()).delete(codeEmailCookie);
    return { step: "email", email: state.email };
  }

  const raw = String(form.get("email") ?? "");
  const typed = normalizeEmail(raw);
  if (!typed) return { step: "email", email: raw, error: emailInvalid };

  // A code that was sent already went to an address that somebody has looked at.
  const use = state.step === "code" ? { email: typed } : emailToUse(typed, form.get("intent"));
  if ("suggestion" in use) return { step: "email", email: raw, suggestion: use.suggestion };
  const email = use.email;

  const result = await publicPost("/api/auth/email/request", { email });
  // The code that came before may still work, so its field stays.
  if (!result.ok) return { step: state.step, email: state.step === "code" ? email : raw, error: errorMessage(result.code, result.status) };

  // Phones load the page again when somebody comes back from their mail (ADR-0175).
  (await cookies()).set(codeEmailCookie, email, cookieOptions(new Date(Date.now() + codeLifetimeMs)));
  return { step: "code", email };
}

export async function verifyCode(state: LoginState, form: FormData): Promise<LoginState> {
  const code = typedCode(form);
  const result = await publicPost<SessionTokens>(
    "/api/auth/email/verify",
    { email: state.email, code },
    { forwardUserAgent: true },
  );

  if (!result.ok) return { ...state, error: errorMessage(result.code, result.status) };

  await setSessionTokens(result.value);
  (await cookies()).delete(codeEmailCookie);
  redirect(safeNextPath(String(form.get("next") ?? "")));
}
