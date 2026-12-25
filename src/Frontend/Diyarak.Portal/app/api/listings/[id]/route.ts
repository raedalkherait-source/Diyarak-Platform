import { getListing, orUnavailable, unavailable } from "@/lib/api";

const headers = { "Cache-Control": "no-store", "X-Robots-Tag": "noindex, nofollow" };

/**
 * A published listing, same-origin, for the comparison page: the listings to compare are kept in
 * the visitor's browser, so the page fetches them there (ADR-0088).
 */
export async function GET(_request: Request, context: { params: Promise<{ id: string }> }): Promise<Response> {
  const { id } = await context.params;

  const listing = await orUnavailable(getListing(id));
  if (listing === unavailable) return Response.json({ error: "unavailable" }, { status: 503, headers });
  if (!listing) return Response.json({ error: "not_found" }, { status: 404, headers });
  return Response.json(listing, { headers });
}
