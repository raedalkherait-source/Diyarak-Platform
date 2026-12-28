/** What a visitor asked to save before signing in, so that it is saved when they come back (ADR-0251). Kept for the tab. */
const key = "diyarak_after_sign_in";
/** Long enough to wait for a code; whoever signs in much later may no longer expect it. */
const validFor = 30 * 60_000;

export function rememberForSignIn(what: string): void {
  try {
    sessionStorage.setItem(key, JSON.stringify({ what, at: Date.now() }));
  } catch {
    // Without storage they press the button again after signing in.
  }
}

/** Whether this was asked for before signing in. True only once. */
export function takeAfterSignIn(what: string): boolean {
  try {
    const asked = JSON.parse(sessionStorage.getItem(key) ?? "null") as { what?: string; at?: number } | null;
    if (asked?.what !== what) return false;
    sessionStorage.removeItem(key);
    return Date.now() - Number(asked.at) < validFor;
  } catch {
    return false;
  }
}
