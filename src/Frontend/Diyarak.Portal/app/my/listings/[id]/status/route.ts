import { revalidatePath, revalidateTag } from "next/cache";
import type { NextRequest } from "next/server";
import { publicListingsTag } from "@/lib/api";
import { isListingId } from "@/lib/contact";
import { managementFetch } from "@/lib/managementApi";
import { ownerStatusCall } from "@/lib/ownerListingStatus";
import { getSessionToken } from "@/lib/session";
import { siteUrl } from "@/lib/site";

const noStore = { "Cache-Control": "no-store" };

/**
 * The owner's status buttons on the listing page: pause, resume, close and ask for a review
 * (ADR-0093). They are plain form posts answered with 303, so the browser loads the result as a new
 * page. As server actions, the browser often never applied the refreshed page: the change was
 * saved, but the buttons and badge stayed as they were until a reload.
 */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;

  // A form post always carries Origin; anything from another site is refused.
  const origin = request.headers.get("origin");
  if (!origin || (origin !== request.nextUrl.origin && origin !== new URL(siteUrl()).origin))
    return new Response(null, { status: 403, headers: noStore });

  if (!(await getSessionToken())) return seeOther("/login");

  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return seeOther(isListingId(id) ? `/my/listings/${id}` : "/my");
  }

  const call = ownerStatusCall(id, String(form.get("action") ?? ""), String(form.get("reason") ?? ""));
  if (!call) return seeOther(isListingId(id) ? `/my/listings/${id}?notice=status-failed` : "/my");

  let ok: boolean;
  try {
    ok = (await managementFetch(call.path, { method: "POST", json: call.json })).ok;
  } catch (error) {
    // An expired session makes managementFetch redirect to the login page.
    const target = redirectTarget(error);
    if (target) return seeOther(target);
    throw error;
  }

  revalidatePath("/my");
  revalidatePath(`/my/listings/${id}`);
  revalidatePath(`/listings/${id}`);
  revalidateTag(publicListingsTag);
  return seeOther(`/my/listings/${id}?notice=${ok ? call.success : call.failure}`);
}

/**
 * A signed-out post is sent to the login page with this path as its next page; after signing in
 * the owner comes back here with a GET, so it opens the listing page again.
 */
export async function GET(_request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  return seeOther(isListingId(id) ? `/my/listings/${id}` : "/my");
}

function seeOther(location: string): Response {
  return new Response(null, { status: 303, headers: { Location: location, ...noStore } });
}

/** The path a Next.js redirect() was heading to; only same-site paths. */
function redirectTarget(error: unknown): string | null {
  const digest = typeof error === "object" && error !== null && "digest" in error ? error.digest : null;
  if (typeof digest !== "string" || !digest.startsWith("NEXT_REDIRECT;")) return null;
  const target = digest.split(";").slice(2, -2).join(";");
  return target.startsWith("/") && !target.startsWith("//") ? target : null;
}
