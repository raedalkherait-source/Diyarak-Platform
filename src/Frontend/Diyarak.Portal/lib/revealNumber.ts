import { NextResponse, type NextRequest } from "next/server";
import { isListingId, nearestForwardedFor } from "@/lib/contact";
import { fetchFromApi } from "@/lib/resilience";
import { getSessionToken } from "@/lib/session";

const apiUrl = (process.env.DIYARAK_API_URL ?? "http://localhost:5080").replace(/\/$/, "");

const noStore = { "Cache-Control": "no-store", "X-Robots-Tag": "noindex, nofollow" };

/** What a number can belong to, as the API calls it. */
type Owner = "listings" | "offplan" | "contractors";

/** Same-origin proxy for revealing a publisher's number; forwards the client address for rate limiting. */
export async function revealNumber(request: NextRequest, owner: Owner, id: string): Promise<NextResponse> {
  if (!isListingId(id)) return NextResponse.json({ error: "not_found" }, { status: 404, headers: noStore });

  const headers: Record<string, string> = { Accept: "application/json" };
  const client = nearestForwardedFor(request.headers.get("x-forwarded-for"));
  if (client) headers["X-Forwarded-For"] = client;
  // Someone signed in has a limit of their own, however many share their address (ADR-0124).
  const token = await getSessionToken();
  if (token) headers.Authorization = `Bearer ${token}`;

  let response: Response;
  try {
    response = await fetchFromApi(`${apiUrl}/api/market/public/${owner}/${id}/contact`, { headers, cache: "no-store" });
  } catch {
    return NextResponse.json({ error: "unavailable" }, { status: 503, headers: noStore });
  }

  // Signing in helps only whoever has not (ADR-0254).
  if (response.status === 429) return NextResponse.json({ error: "rate_limited", signedIn: token !== null }, { status: 429, headers: noStore });
  if (response.status === 404) return NextResponse.json({ error: "not_found" }, { status: 404, headers: noStore });
  // Not the same as an owner without a number: trying again helps (ADR-0145).
  if (!response.ok) return NextResponse.json({ error: "unavailable" }, { status: 503, headers: noStore });

  return NextResponse.json(await response.json(), { headers: noStore });
}
