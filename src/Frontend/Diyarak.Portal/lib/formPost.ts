import type { NextRequest } from "next/server";
import { isListingId } from "@/lib/contact";
import { isLocation, type FormReply } from "@/lib/formReply";
import { getSessionToken } from "@/lib/session";
import { isSiteOrigin } from "@/lib/site";

/**
 * Helpers for the owner's form posts on the listing page (ADR-0093, ADR-0099, ADR-0100). Buttons are
 * plain form posts answered with 303; forms that show errors beside their fields post with fetch and
 * get JSON. Either way the browser then loads the result as a new page instead of applying a
 * refreshed page in place, which Next.js often never finished on published listings.
 */

export const noStore = { "Cache-Control": "no-store" };

/** A form post always carries Origin; one that is missing or from another site is refused. */
export function isSameSiteFormPost(request: NextRequest): boolean {
  const origin = request.headers.get("origin");
  return origin !== null && isSiteOrigin(request, origin);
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

/** The listing page, or the owner's listings when the id is not one. */
export function listingPage(listingId: string, notice: string | null = null): string {
  if (!isListingId(listingId)) return "/my";
  return `/my/listings/${listingId}${notice ? `?notice=${notice}` : ""}`;
}

/** The owner's page of a project (ADR-0209). */
export function projectPage(projectId: string, notice: string | null = null): string {
  if (!isListingId(projectId)) return "/my/projects";
  return `/my/projects/${projectId}${notice ? `?notice=${notice}` : ""}`;
}

/** The owner's page of a contractor profile, of which an account has one (ADR-0215). */
export function contractorPage(_contractorId: string, notice: string | null = null): string {
  return `/my/contractor${notice ? `?notice=${notice}` : ""}`;
}

/**
 * Runs one of the listing page's forms (ADR-0100). A fetch post asking for JSON gets the form's state
 * to show, or { location } to load next. A plain post (sent before the page's script was ready) is
 * answered with 303: to that location, or back to the listing page with a notice.
 */
export async function handleFormPost<State extends object>(
  request: NextRequest,
  listingId: string,
  failed: State,
  run: (form: FormData) => Promise<FormReply<State>>,
  page: (id: string, notice?: string | null) => string = listingPage,
): Promise<Response> {
  if (!isSameSiteFormPost(request)) return new Response(null, { status: 403, headers: noStore });

  const asJson = (request.headers.get("accept") ?? "").includes("application/json");
  const answer = (reply: FormReply<State>) =>
    asJson
      ? Response.json(reply, { headers: noStore })
      : seeOther(isLocation(reply) ? reply.location : page(listingId, "form-failed"));

  if (!isListingId(listingId)) return answer({ location: page(listingId) });
  if (!(await getSessionToken())) return answer({ location: `/login?next=${encodeURIComponent(page(listingId))}` });

  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return answer(failed);
  }

  try {
    return answer(await run(form));
  } catch (error) {
    // An expired session makes managementFetch redirect to the login page.
    const target = redirectTarget(error);
    if (target) return answer({ location: target });
    throw error;
  }
}

/**
 * A signed-out post is sent to the login page with the form's path as its next page; after signing
 * in the owner comes back with a GET, which opens the listing page again.
 */
export async function backToListing(_request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return seeOther(listingPage(id));
}
