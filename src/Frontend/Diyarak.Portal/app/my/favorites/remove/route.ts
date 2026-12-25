import type { NextRequest } from "next/server";
import { isListingId } from "@/lib/contact";
import { isSameSiteFormPost, noStore, redirectTarget, seeOther } from "@/lib/formPost";
import { managementFetch } from "@/lib/managementApi";
import { getSessionToken } from "@/lib/session";

/**
 * Removes a saved listing that was sold or rented (ADR-0113): its page no longer has the save
 * button. A plain form post answered with 303, like the owner's buttons (ADR-0093).
 */
export async function POST(request: NextRequest): Promise<Response> {
  if (!isSameSiteFormPost(request)) return new Response(null, { status: 403, headers: noStore });

  if (!(await getSessionToken())) return seeOther("/login?next=/my/favorites");

  let listingId: string;
  try {
    listingId = String((await request.formData()).get("listingId") ?? "");
  } catch {
    return seeOther("/my/favorites");
  }
  if (!isListingId(listingId)) return seeOther("/my/favorites");

  try {
    const { ok } = await managementFetch(`/api/market/favorites/${listingId}`, { method: "DELETE" });
    return seeOther(`/my/favorites?notice=${ok ? "removed" : "remove-failed"}#notice`);
  } catch (error) {
    // An expired session makes managementFetch redirect to the login page.
    const target = redirectTarget(error);
    if (target) return seeOther(target);
    throw error;
  }
}

/** Reached with a GET only by hand or after signing in again. */
export function GET(): Response {
  return seeOther("/my/favorites");
}
