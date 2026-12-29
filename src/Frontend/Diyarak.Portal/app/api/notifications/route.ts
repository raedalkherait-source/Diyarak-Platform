import { loadNotifications } from "@/lib/loadNotifications";
import { getSessionToken } from "@/lib/session";

const headers = { "Cache-Control": "no-store", "X-Robots-Tag": "noindex, nofollow" };

/** What the bell has now, for the mark in the header of every page (ADR-0277). Only the ids: the header shows how many are unread. */
export async function GET(): Promise<Response> {
  if (!(await getSessionToken())) return Response.json({ ids: [] }, { headers });
  try {
    return Response.json({ ids: (await loadNotifications()).map(({ id }) => id) }, { headers });
  } catch {
    // The session has ended, and the pages of the account ask for a new sign-in. A mark must not.
    return Response.json({ ids: [] }, { headers });
  }
}
