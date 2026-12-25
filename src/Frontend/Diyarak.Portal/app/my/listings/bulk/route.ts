import { revalidatePath } from "next/cache";
import type { NextRequest } from "next/server";
import { bulkResultHref, runBulk, type BulkResult } from "@/lib/bulkListings";
import { isSameSiteFormPost, noStore, redirectTarget, seeOther } from "@/lib/formPost";
import { parseMyListingsView } from "@/lib/myListings";
import { refreshPublicPages } from "@/lib/publicCache";
import { getSessionToken } from "@/lib/session";

/** Publishes or deletes the drafts chosen in the owner's list (ADR-0130). A plain form post, as in ADR-0093. */
export async function POST(request: NextRequest): Promise<Response> {
  if (!isSameSiteFormPost(request)) return new Response(null, { status: 403, headers: noStore });
  if (!(await getSessionToken())) return seeOther("/login?next=/my");

  let form: FormData;
  try {
    form = await request.formData();
  } catch {
    return seeOther("/my");
  }

  const text = (name: string) => String(form.get(name) ?? "");
  const view = parseMyListingsView({ status: text("status"), q: text("q"), page: text("page") });
  const chosen = form.getAll("draft").map(String);
  const action: BulkResult["action"] | null = text("action") === "publish" ? "publish" : text("action") === "delete" ? "delete" : null;
  if (!action) return seeOther("/my");

  if (action === "delete" && chosen.length > 0 && text("confirm") !== "yes")
    return seeOther(bulkResultHref(view, { action, done: 0, submitted: 0, left: chosen.length, reason: "confirm_required" }));

  try {
    return seeOther(bulkResultHref(view, await runBulk(action, chosen)));
  } catch (error) {
    // An expired session makes managementFetch redirect to the login page.
    const target = redirectTarget(error);
    if (target) return seeOther(target);
    throw error;
  } finally {
    revalidatePath("/my");
    refreshPublicPages();
  }
}

/** Where signing in may lead back to. */
export function GET(): Response {
  return seeOther("/my");
}
