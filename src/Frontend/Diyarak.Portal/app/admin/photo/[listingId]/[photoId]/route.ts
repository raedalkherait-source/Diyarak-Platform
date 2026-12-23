import { NextResponse } from "next/server";
import { isListingId } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { getSessionToken } from "@/lib/session";

const notFound = () => new NextResponse(null, { status: 404, headers: { "Cache-Control": "no-store" } });

/**
 * Streams a photo of a listing in any status to a moderator reviewing it (ADR-0091). The API checks
 * the moderator role with the session token; anyone else gets 404 here.
 */
export async function GET(_request: Request, context: { params: Promise<{ listingId: string; photoId: string }> }) {
  const { listingId, photoId } = await context.params;
  const token = await getSessionToken();

  if (!token || !isListingId(listingId) || !isListingId(photoId)) return notFound();

  const response = await fetch(`${apiBaseUrl()}/api/moderation/listings/${listingId}/photos/${photoId}/content`, {
    headers: { Authorization: `Bearer ${token}` },
    cache: "no-store",
  });

  if (!response.ok || !response.body) return notFound();

  return new NextResponse(response.body, {
    headers: {
      "Content-Type": response.headers.get("Content-Type") ?? "application/octet-stream",
      "Cache-Control": "private, no-store",
    },
  });
}
