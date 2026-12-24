import type { NextRequest } from "next/server";
import { siteUrl } from "@/lib/site";

/**
 * Helpers for the owner's plain form posts on the listing page (ADR-0093, ADR-0099). Each is answered
 * with 303, so the browser loads the result as a new page instead of applying a refreshed page in place.
 */

export const noStore = { "Cache-Control": "no-store" };

/** A form post always carries Origin; one that is missing or from another site is refused. */
export function isSameSiteFormPost(request: NextRequest): boolean {
  const origin = request.headers.get("origin");
  return origin !== null && (origin === request.nextUrl.origin || origin === new URL(siteUrl()).origin);
}

export function seeOther(location: string): Response {
  return new Response(null, { status: 303, headers: { Location: location, ...noStore } });
}

/** The path a Next.js redirect() was heading to; only same-site paths. */
export function redirectTarget(error: unknown): string | null {
  const digest = typeof error === "object" && error !== null && "digest" in error ? error.digest : null;
  if (typeof digest !== "string" || !digest.startsWith("NEXT_REDIRECT;")) return null;
  const target = digest.split(";").slice(2, -2).join(";");
  return target.startsWith("/") && !target.startsWith("//") ? target : null;
}
