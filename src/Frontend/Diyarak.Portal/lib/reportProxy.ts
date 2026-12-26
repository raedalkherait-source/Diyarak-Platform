import { NextResponse, type NextRequest } from "next/server";
import { isListingId, nearestForwardedFor } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { fetchFromApi } from "@/lib/resilience";
import { isSiteOrigin } from "@/lib/site";

const noStore = { "Cache-Control": "no-store" };

/**
 * Same-origin proxy for an anonymous report on a listing or a review. Checks the id and reason,
 * and forwards the client address so the API can rate-limit per client.
 */
export async function forwardReport(
  request: NextRequest,
  id: string,
  reasons: Record<string, string>,
  apiPath: (id: string) => string,
): Promise<NextResponse> {
  // Requests without Origin are not from a browser on another site, so they are let through.
  const origin = request.headers.get("origin");
  if (origin && !isSiteOrigin(request, origin))
    return NextResponse.json({ error: "forbidden" }, { status: 403, headers: noStore });

  let body: { reason?: unknown; comment?: unknown };
  try {
    body = (await request.json()) as typeof body;
  } catch {
    return NextResponse.json({ error: "invalid" }, { status: 400, headers: noStore });
  }

  const reason = typeof body?.reason === "string" ? body.reason : "";
  const comment = typeof body?.comment === "string" ? body.comment.slice(0, 500) : undefined;
  if (!isListingId(id) || !Object.hasOwn(reasons, reason))
    return NextResponse.json({ error: "invalid" }, { status: 400, headers: noStore });

  const headers: Record<string, string> = { "Content-Type": "application/json", Accept: "application/json" };
  const client = nearestForwardedFor(request.headers.get("x-forwarded-for"));
  if (client) headers["X-Forwarded-For"] = client;

  try {
    const response = await fetchFromApi(`${apiBaseUrl()}${apiPath(id)}`, {
      method: "POST",
      headers,
      body: JSON.stringify({ reason, comment }),
      cache: "no-store",
    });
    return NextResponse.json({ ok: response.ok }, { status: response.ok ? 202 : response.status, headers: noStore });
  } catch {
    return NextResponse.json({ error: "unavailable" }, { status: 503, headers: noStore });
  }
}
