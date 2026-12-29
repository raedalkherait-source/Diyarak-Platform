import { loadNotifications } from "@/lib/loadNotifications";
import { managementFetch } from "@/lib/managementApi";
import { getSessionToken } from "@/lib/session";

const headers = { "Cache-Control": "no-store", "X-Robots-Tag": "noindex, nofollow" };

const nothing = { ids: [], waiting: 0 };

/**
 * What the bell has now, for the mark in the header of every page (ADR-0277). Only the ids: the header shows how many are unread.
 * For moderators also how much waits for them (ADR-0279); everybody else gets 403 for that.
 */
export async function GET(): Promise<Response> {
  if (!(await getSessionToken())) return Response.json(nothing, { headers });
  try {
    const [notifications, work] = await Promise.all([
      loadNotifications(),
      managementFetch<{ count: number }>("/api/moderation/waiting", { allowForbidden: true }),
    ]);
    return Response.json({ ids: notifications.map(({ id }) => id), waiting: work.ok ? work.value.count : 0 }, { headers });
  } catch {
    // The session has ended, and the pages of the account ask for a new sign-in. A mark must not.
    return Response.json(nothing, { headers });
  }
}
