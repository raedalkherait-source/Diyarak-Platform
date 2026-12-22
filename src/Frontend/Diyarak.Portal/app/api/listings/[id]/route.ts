import { isListingId, nearestForwardedFor } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { fetchWithDeadline, timeoutFrom } from "@/lib/resilience";

const timeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 8000);
const noStore = { "Cache-Control": "no-store", "X-Robots-Tag": "noindex, nofollow" };

/**
 * A published listing, same-origin, for the comparison page: the listings to compare are kept in
 * the visitor's browser, so the page fetches them there (ADR-0088).
 */
export async function GET(request: Request, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;
  if (!isListingId(id)) return Response.json({ error: "not_found" }, { status: 404, headers: noStore });

  const headers: Record<string, string> = { Accept: "application/json" };
  const client = nearestForwardedFor(request.headers.get("x-forwarded-for"));
  if (client) headers["X-Forwarded-For"] = client;

  let response: Response;
  try {
    response = await fetchWithDeadline(`${apiBaseUrl()}/api/market/public/listings/${id}`, { headers, cache: "no-store" }, timeoutMs);
  } catch {
    return Response.json({ error: "unavailable" }, { status: 503, headers: noStore });
  }

  if (response.status >= 500) return Response.json({ error: "unavailable" }, { status: 503, headers: noStore });
  if (!response.ok) return Response.json({ error: "not_found" }, { status: 404, headers: noStore });

  return new Response(await response.text(), {
    headers: {
      "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "public, max-age=60",
      "X-Robots-Tag": "noindex, nofollow",
    },
  });
}
