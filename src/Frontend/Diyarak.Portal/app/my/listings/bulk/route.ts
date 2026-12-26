import { revalidatePath } from "next/cache";
import type { NextRequest } from "next/server";
import { bulkBoxes, bulkResultHref, parseBulkAction, runBulk } from "@/lib/bulkListings";
import { isSameSiteFormPost, noStore, redirectTarget, seeOther } from "@/lib/formPost";
import { parseMyListingsView } from "@/lib/myListings";
import { refreshPublicPages } from "@/lib/publicCache";
import { getSessionToken } from "@/lib/session";

/** Publishes, deletes, confirms or resumes the listings chosen in the owner's list (ADR-0130, ADR-0163). A plain form post, as in ADR-0093. */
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
  const action = parseBulkAction(text("action"));
  if (!action) return seeOther("/my");
  const chosen = form.getAll(bulkBoxes[action]).map(String);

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
