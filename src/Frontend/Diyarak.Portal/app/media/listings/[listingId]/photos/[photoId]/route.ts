import { isListingId } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { timeoutFrom } from "@/lib/resilience";

// Waits only for the API's response headers; the image itself then streams through.
const headersTimeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 8000);

/** Photo content never changes for a given photo id, so a found photo is cacheable forever. */
const foundHeaders = {
  "Cache-Control": "public, max-age=31536000, immutable",
  "Cross-Origin-Resource-Policy": "same-origin",
};

/** Missing or unavailable photos must not be cached, or a photo would stay broken once it exists. */
const missingHeaders = { "Cache-Control": "no-store", "Cross-Origin-Resource-Policy": "same-origin" };

/**
 * Serves listing photos from the portal origin (ADR-0087), and is the source the image optimizer
 * reads for next/image. This is a route handler, not a next.config rewrite: rewrites are fixed at
 * build time, and the container image is built without DIYARAK_API_URL, so a rewrite pointed every
 * photo at localhost. The handler reads the API address when it runs.
 */
export async function GET(
  request: Request,
  context: { params: Promise<{ listingId: string; photoId: string }> },
): Promise<Response> {
  const { listingId, photoId } = await context.params;
  if (!isListingId(listingId) || !isListingId(photoId)) return new Response(null, { status: 404, headers: missingHeaders });

  const headers: Record<string, string> = { Accept: "image/*" };
  const ifNoneMatch = request.headers.get("If-None-Match");
  if (ifNoneMatch) headers["If-None-Match"] = ifNoneMatch;

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), headersTimeoutMs);
  let upstream: Response;
  try {
    upstream = await fetch(`${apiBaseUrl()}/api/market/public/listings/${listingId}/photos/${photoId}`, {
      headers,
      cache: "no-store",
      signal: controller.signal,
    });
  } catch (error) {
    console.error(`Listing photo ${photoId} could not be loaded from the API: ${(error as Error).message}`);
    return new Response(null, { status: 503, headers: { ...missingHeaders, "Retry-After": "5" } });
  } finally {
    clearTimeout(timer);
  }

  const etag = upstream.headers.get("ETag");
  if (upstream.status === 304) {
    return new Response(null, { status: 304, headers: { ...foundHeaders, ...(etag ? { ETag: etag } : {}) } });
  }

  const contentType = upstream.headers.get("Content-Type") ?? "";
  if (!upstream.ok || !upstream.body || !contentType.startsWith("image/")) {
    await upstream.body?.cancel();
    const status = upstream.status >= 500 ? 503 : 404;
    return new Response(null, { status, headers: missingHeaders });
  }

  const length = upstream.headers.get("Content-Length");
  return new Response(upstream.body, {
    headers: {
      ...foundHeaders,
      "Content-Type": contentType,
      ...(length ? { "Content-Length": length } : {}),
      ...(etag ? { ETag: etag } : {}),
    },
  });
}
