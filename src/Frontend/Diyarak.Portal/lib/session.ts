import "server-only";
import { cookies } from "next/headers";
import { accountDeletedCookie } from "./accountDeleted";
import { accessCookie, cookieOptions, refreshCookie, tokenExpiryMs, tokenSubject, type SessionTokens } from "./sessionCookies";

export const sessionCookie = accessCookie;

export async function getSessionToken(): Promise<string | null> {
  const token = (await cookies()).get(accessCookie)?.value;
  if (!token) return null;
  const expiry = tokenExpiryMs(token);
  return expiry && expiry > Date.now() ? token : null;
}

/** The id of the account that is signed in. The browser keeps what somebody types under it, away from the next person (ADR-0267). */
export async function accountId(): Promise<string> {
  const token = await getSessionToken();
  return (token && tokenSubject(token)) ?? "";
}

export async function getRefreshToken(): Promise<string | null> {
  return (await cookies()).get(refreshCookie)?.value ?? null;
}

/** Stores the access token and, when present, the long-lived refresh token as httpOnly cookies. */
export async function setSessionTokens(tokens: SessionTokens): Promise<void> {
  const jar = await cookies();
  jar.set(accessCookie, tokens.accessToken, cookieOptions(new Date(tokens.expiresAt)));
  if (tokens.refreshToken && tokens.refreshTokenExpiresAt)
    jar.set(refreshCookie, tokens.refreshToken, cookieOptions(new Date(tokens.refreshTokenExpiresAt)));
}

/** After a deletion the page that follows also erases what the browser keeps (ADR-0261). */
export async function clearSession(accountDeleted = false): Promise<void> {
  const jar = await cookies();
  jar.delete(accessCookie);
  jar.delete(refreshCookie);
  if (accountDeleted) jar.set(accountDeletedCookie, "1", { path: "/", maxAge: 300, sameSite: "lax", secure: process.env.NODE_ENV === "production" });
}
