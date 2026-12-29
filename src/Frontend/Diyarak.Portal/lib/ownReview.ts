import "server-only";
import { headers } from "next/headers";
import type { PublicReview } from "./api";
import { forwardedFor } from "./contact";
import { apiBaseUrl } from "./managementApi";
import { ApiUnavailableError, fetchWithDeadline, timeoutFrom } from "./resilience";
import { getSessionToken } from "./session";
import { tokenSubject } from "./sessionCookies";

/** What the reviews offer whoever opens the page (ADR-0255). */
export interface OwnReview {
  signedIn: boolean;
  /** The id of the account, or "". */
  account: string;
  /** Nobody reviews their own profile. */
  isOwner: boolean;
  review: PublicReview | null;
}

const timeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 15_000);

/**
 * The page is public, so a session that was ended elsewhere makes a visitor of them here, and does not lead to the sign-in page. When the
 * API does not answer, they may write: it says so itself if they have already.
 */
export async function getOwnReview(subjectId: string): Promise<OwnReview> {
  const token = await getSessionToken();
  if (!token) return { signedIn: false, account: "", isOwner: false, review: null };
  const account = tokenSubject(token) ?? "";
  try {
    const response = await fetchWithDeadline(
      `${apiBaseUrl()}/api/market/reviews/mine?subjectId=${encodeURIComponent(subjectId)}`,
      { headers: { Accept: "application/json", Authorization: `Bearer ${token}`, ...forwardedFor(await headers()) }, cache: "no-store" },
      timeoutMs,
    );
    if (response.status === 401 || response.status === 403) return { signedIn: false, account: "", isOwner: false, review: null };
    if (response.ok) return { signedIn: true, account, ...((await response.json()) as Omit<OwnReview, "signedIn" | "account">) };
  } catch (error) {
    if (!(error instanceof ApiUnavailableError)) throw error;
  }
  return { signedIn: true, account, isOwner: false, review: null };
}
