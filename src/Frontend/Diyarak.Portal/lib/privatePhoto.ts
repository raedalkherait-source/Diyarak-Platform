import { NextResponse } from "next/server";
import { forwardedFor, isListingId } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { previewWidths, requestedWidth } from "@/lib/photoPreview";
import { resizePhoto, withResizeSlot } from "@/lib/photoResize";
import { fetchFromApi, fetchWithDeadline, timeoutFrom } from "@/lib/resilience";
import { getSessionToken } from "@/lib/session";

const timeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 8000);

/** WebP quality of the previews (ADR-0103). */
const previewQuality = 75;

const noStore = { "Cache-Control": "no-store" };
const notFound = () => new NextResponse(null, { status: 404, headers: noStore });

/**
 * Streams a listing photo in any status from an API route the session token can read: the owner's
 * or the moderator's. The original stays uncached. With `?w=320` or `?w=640` it answers a small WebP preview instead,
 * which the browser may keep for a day: photo ids never change, and previews of another user's
 * photos are never shared because the response is private.
 */
export async function privatePhotoResponse(
  request: Request,
  listingId: string,
  photoId: string,
  apiPath: (listingId: string, photoId: string) => string,
): Promise<Response> {
  const width = requestedWidth(new URL(request.url).searchParams, previewWidths);
  if (width === "invalid") return new NextResponse(null, { status: 400, headers: noStore });

  const token = await getSessionToken();
  if (!token || !isListingId(listingId) || !isListingId(photoId)) return notFound();

  const url = `${apiBaseUrl()}${apiPath(listingId, photoId)}`;
  const init: RequestInit = { headers: { Authorization: `Bearer ${token}`, ...forwardedFor(request.headers) }, cache: "no-store" };
  if (width === null) return original(await fetchFromApi(url, init));

  try {
    return await withResizeSlot(async () => {
      const response = await fetchWithDeadline(url, init, timeoutMs);
      if (!response.ok) return original(response);

      const photo = new Uint8Array(await response.arrayBuffer());
      const preview = await resizePhoto(photo, width, "webp", previewQuality);
      if (!preview) return original(new Response(photo, response));

      return new NextResponse(preview, {
        headers: {
          "Content-Type": "image/webp",
          "Content-Length": String(preview.byteLength),
          "Cache-Control": "private, max-age=86400",
        },
      });
    });
  } catch (error) {
    console.error(`Photo ${photoId} could not be loaded from the API: ${(error as Error).message}`);
    return new NextResponse(null, { status: 503, headers: { ...noStore, "Retry-After": "5" } });
  }
}

/** The photo as uploaded, never kept by the browser. */
function original(response: Response): Response {
  if (!response.ok || !response.body) return notFound();
  const contentType = response.headers.get("Content-Type") ?? "application/octet-stream";
  return new NextResponse(response.body, { headers: { "Content-Type": contentType, "Cache-Control": "private, no-store" } });
}
