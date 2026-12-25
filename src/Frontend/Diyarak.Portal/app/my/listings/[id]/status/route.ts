import { revalidatePath, revalidateTag } from "next/cache";
import type { NextRequest } from "next/server";
import { publicListingsTag } from "@/lib/api";
import { isListingId } from "@/lib/contact";
import { managementFetch } from "@/lib/managementApi";
import { ownerStatusCall } from "@/lib/ownerListingStatus";
import { isSameSiteFormPost, noStore, redirectTarget, seeOther } from "@/lib/formPost";
import { getSessionToken } from "@/lib/session";

/**
 * The owner's status buttons on the listing page: pause, resume, close, ask for a review (ADR-0093)
 * and withdraw from review before publication (ADR-0109). They are plain form posts answered with 303, so the browser loads the result as a new
 * page. As server actions, the browser often never applied the refreshed page: the change was
 * saved, but the buttons and badge stayed as they were until a reload.
 */
export async function POST(request: NextRequest, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;

  if (!isSameSiteFormPost(request)) return new Response(null, { status: 403, headers: noStore });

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
