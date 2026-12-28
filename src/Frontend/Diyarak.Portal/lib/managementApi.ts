import "server-only";
import { headers } from "next/headers";
import { redirect } from "next/navigation";
import { nearestForwardedFor } from "./contact";
import { pageHeader, safeNextPath } from "./redirects";
import { ApiUnavailableError, fetchWithDeadline, timeoutFrom } from "./resilience";
import { getSessionToken } from "./session";
import type { ManagementProperty } from "./listingForm";
import type { ListingPrice } from "./types";

const apiUrl = (process.env.DIYARAK_API_URL ?? "http://localhost:5080").replace(/\/$/, "");

/** Dashboard calls may upload photos, so they get a generous deadline; sign-in calls a short one. */
const managementTimeoutMs = timeoutFrom(process.env.DIYARAK_MANAGEMENT_TIMEOUT_MS, 60_000);
const publicPostTimeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 15_000);

/** Result returned when the API cannot be reached, so forms show a message instead of crashing. */
const unavailableResult = { ok: false, status: 503, code: null } as const;

async function tryFetch(url: string, init: RequestInit, timeoutMs: number): Promise<Response | null> {
  try {
    return await fetchWithDeadline(url, init, timeoutMs);
  } catch (error) {
    if (error instanceof ApiUnavailableError) return null;
    throw error;
  }
}

export interface ManagementListing {
  listingId: string;
  version: number;
  status: "Draft" | "Published" | "Paused" | "Closed" | "Suspended" | "PendingReview";
  subject: { subjectId: string; subjectType: string };
  context: { publishingRole: string; transactionIntent: string } | null;
  headline: string | null;
  description: string | null;
  price: ListingPrice | null;
  availableFromDate: string | null;
  contact: { allowCalls: boolean; allowWhatsApp: boolean } | null;
  closureReason: "Sold" | "Rented" | "Withdrawn" | null;
  /** When the listing was closed; null for one closed before the time was recorded (ADR-0113). */
  closedAt: string | null;
  /** Until when its page tells visitors it was sold or rented (ADR-0113). */
  closurePublicUntil: string | null;
  /** Why moderators suspended the listing, or refused to publish a draft (ADR-0108). */
  moderationNote: string | null;
  /**
   * Since when moderators have the listing to review: the owner asked again about a suspended
   * listing (ADR-0093), or sent a draft for review before publication (ADR-0108).
   */
  reviewRequestedAt: string | null;
  /**
   * When the owner last showed the listing is still available: publishing, editing, resuming or
   * confirming it (ADR-0110).
   */
  confirmedAt: string | null;
  /** When the listing was paused because nobody confirmed it in time (ADR-0110). */
  expiredAt: string | null;
  /** The time to confirm a Published listing by so it stays shown; null while expiry is off. */
  confirmBy: string | null;
  /** Only in the list of the owner's listings (ADR-0249). */
  property?: ManagementProperty;
}

export interface ManagementPhoto {
  photoId: string;
  position: number;
  contentType: string;
  sizeBytes: number;
  uploadedAt: string;
  url: string;
}

/** `status` on success tells 200/204 from 202, which means accepted for later (ADR-0108). */
export type ApiResult<T> = { ok: true; value: T; status?: number } | { ok: false; status: number; code: string | null };

async function forwardedHeaders(): Promise<Record<string, string>> {
  const client = nearestForwardedFor((await headers()).get("x-forwarded-for"));
  return client ? { "X-Forwarded-For": client } : {};
}

/** The page the visitor is on, for the address of the sign-in page (ADR-0252). */
async function comeBack(separator: "?" | "&"): Promise<string> {
  const page = safeNextPath((await headers()).get(pageHeader), "");
  return page && `${separator}next=${encodeURIComponent(page)}`;
}

/** Calls an authenticated management route. Missing or expired sessions redirect to login. */
export async function managementFetch<T>(
  path: string,
  init: { method?: string; json?: unknown; body?: BodyInit; contentType?: string; allowForbidden?: boolean } = {},
): Promise<ApiResult<T>> {
  const token = await getSessionToken();
  if (!token) redirect(`/login${await comeBack("?")}`);

  const requestHeaders: Record<string, string> = {
    Accept: "application/json",
    Authorization: `Bearer ${token}`,
    ...(await forwardedHeaders()),
  };

  let body = init.body;
  if (init.json !== undefined) {
    body = JSON.stringify(init.json);
    requestHeaders["Content-Type"] = "application/json";
  } else if (init.contentType) {
    requestHeaders["Content-Type"] = init.contentType;
  }

  const response = await tryFetch(
    `${apiUrl}${path}`,
    { method: init.method ?? "GET", headers: requestHeaders, body, cache: "no-store" },
    managementTimeoutMs,
  );
  if (!response) return unavailableResult;

  if (response.status === 403 && init.allowForbidden) return { ok: false, status: 403, code: null };
  // 403 is a session that was ended on another device. Pages that not every account may open allow it, and say so.
  if (response.status === 401 || response.status === 403) redirect(`/login?expired=1${await comeBack("&")}`);

  if (!response.ok) {
    let code: string | null = null;
    try {
      code = ((await response.json()) as { code?: string }).code ?? null;
    } catch {
      code = null;
    }
    return { ok: false, status: response.status, code };
  }

  const text = await response.text();
  return { ok: true, value: (text ? JSON.parse(text) : null) as T, status: response.status };
}

/**
 * Anonymous call used by the sign-in flow. With `forwardUserAgent` the visitor's browser
 * User-Agent is sent instead of the server's, so the API can name the device (ADR-0098).
 */
export async function publicPost<T>(path: string, json: unknown, options: { forwardUserAgent?: boolean } = {}): Promise<ApiResult<T>> {
  const userAgent = options.forwardUserAgent ? (await headers()).get("user-agent") : null;
  const response = await tryFetch(
    `${apiUrl}${path}`,
    {
      method: "POST",
      headers: {
        "Content-Type": "application/json",
        Accept: "application/json",
        ...(await forwardedHeaders()),
        ...(userAgent ? { "User-Agent": userAgent } : {}),
      },
      body: JSON.stringify(json),
      cache: "no-store",
    },
    publicPostTimeoutMs,
  );
  if (!response) return unavailableResult;

  if (!response.ok) {
    let code: string | null = null;
    try {
      code = ((await response.json()) as { code?: string }).code ?? null;
    } catch {
      code = null;
    }
    return { ok: false, status: response.status, code };
  }

  const text = await response.text();
  return { ok: true, value: (text ? JSON.parse(text) : null) as T };
}

export function apiBaseUrl(): string {
  return apiUrl;
}
