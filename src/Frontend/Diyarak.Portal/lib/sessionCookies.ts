/** Cookie names and helpers shared by proxy.ts and server code (no server-only imports). */
export const accessCookie = "diyarak_session";
export const refreshCookie = "diyarak_refresh";

/** The address that a sign-in code was sent to, for as long as the code works. */
export const codeEmailCookie = "diyarak_code_email";
/** The new address of an account that a code was sent to (ADR-0269). */
export const newEmailCookie = "diyarak_new_email";
export const codeLifetimeMs = 15 * 60 * 1000;

/** Renew this long before the access token expires so in-flight requests stay authenticated. */
export const renewBeforeExpiryMs = 2 * 60 * 1000;

/** Reads the claims without verifying the signature; the API verifies every request. */
function claimsOf(token: string): { exp?: unknown; sub?: unknown } {
  const payload = token.split(".")[1];
  if (!payload) return {};
  try {
    const normalized = payload.replace(/-/g, "+").replace(/_/g, "/");
    return (JSON.parse(atob(normalized.padEnd(normalized.length + ((4 - (normalized.length % 4)) % 4), "="))) as object | null) ?? {};
  } catch {
    return {};
  }
}

export function tokenExpiryMs(token: string): number | null {
  const { exp } = claimsOf(token);
  return typeof exp === "number" ? exp * 1000 : null;
}

/** The id of the account that is signed in. */
export function tokenSubject(token: string): string | null {
  const { sub } = claimsOf(token);
  return typeof sub === "string" ? sub : null;
}

export function needsRenewal(accessToken: string | undefined, now: number): boolean {
  if (!accessToken) return true;
  const expiry = tokenExpiryMs(accessToken);
  return expiry === null || expiry - now < renewBeforeExpiryMs;
}

export interface SessionTokens {
  accessToken: string;
  expiresAt: string;
  refreshToken?: string | null;
  refreshTokenExpiresAt?: string | null;
}

export function cookieOptions(expires: Date) {
  return {
    httpOnly: true,
    secure: process.env.NODE_ENV === "production",
    sameSite: "lax" as const,
    path: "/",
    expires,
  };
}
