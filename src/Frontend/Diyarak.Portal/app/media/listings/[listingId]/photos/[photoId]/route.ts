import { forwardedFor, isListingId } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { dropPhotoCopies, photoCopy } from "@/lib/photoCopies";
import { publicPhotoQuality, publicPhotoWidths, requestedWidth } from "@/lib/photoPreview";
import { resizePhoto, withResizeSlot, type PhotoFormat } from "@/lib/photoResize";
import { publicAnswer } from "@/lib/publicCache";
import { ApiUnavailableError, fetchFromApi, fetchWithDeadline, timeoutFrom } from "@/lib/resilience";

const timeoutMs = timeoutFrom(process.env.DIYARAK_API_TIMEOUT_MS, 8000);

/**
 * Photo content never changes for a given photo id, so the visitor's browser keeps it. `private`
 * keeps it out of shared caches, which would go on serving it after the listing has ended.
 */
const foundHeaders = {
  "Cache-Control": "private, max-age=31536000, immutable",
  "Cross-Origin-Resource-Policy": "same-origin",
};

/** Missing or unavailable photos must not be cached, or a photo would stay broken once it exists. */
const missingHeaders = { "Cache-Control": "no-store", "Cross-Origin-Resource-Policy": "same-origin" };

/**
 * Serves listing photos from the portal origin (ADR-0087). With `?w=` it answers a resized copy,
 * which is what pages show; without, the original. Either only while the API says the photo is
 * public, and for copies that answer is at most 30 seconds old (ADR-0112).
 *
 * This is a route handler, not a next.config rewrite: rewrites are fixed at build time, and the
 * container image is built without DIYARAK_API_URL. The handler reads the API address when it runs.
 */
export async function GET(
  request: Request,
  context: { params: Promise<{ listingId: string; photoId: string }> },
): Promise<Response> {
  const { listingId, photoId } = await context.params;
  if (!isListingId(listingId) || !isListingId(photoId)) return withoutPhoto(404);

  const width = requestedWidth(new URL(request.url).searchParams, publicPhotoWidths);
  if (width === "invalid") return withoutPhoto(400);

  // One spelling for each photo, whatever the case of the ids in the address.
  const path = `/api/market/public/listings/${listingId}/photos/${photoId}`.toLowerCase();
  try {
    return width === null ? await original(request, path) : await resized(request, path, width);
  } catch (error) {
    console.error(`Listing photo ${photoId} could not be loaded from the API: ${(error as Error).message}`);
    return withoutPhoto(503);
  }
}

function withoutPhoto(status: 400 | 404 | 503): Response {
  return new Response(null, { status, headers: { ...missingHeaders, ...(status === 503 ? { "Retry-After": "5" } : {}) } });
}

/** Whether the API has this photo for the public. Throws when it did not say, as on a full rate limit. */
async function isFound(response: Response): Promise<boolean> {
  if (response.ok || response.status === 304) return true;
  await response.body?.cancel();
  if (response.status === 404 || response.status === 400) return false;
  throw new ApiUnavailableError(`Diyarak API returned ${response.status}`);
}

/** The type of a photo the API answered, or null when there is none. */
async function photoType(response: Response): Promise<string | null> {
  if (!(await isFound(response))) return null;
  const type = response.headers.get("Content-Type");
  if (type?.startsWith("image/")) return type;
  await response.body?.cancel();
  return null;
}

async function resized(request: Request, path: string, width: number): Promise<Response> {
  const headers = { Accept: "image/*", ...forwardedFor(request.headers) };

  const found = await publicAnswer(path, async () => {
    // The API's entity tag is the photo id, so a photo that is still public costs an empty 304.
    const entityTag = `"${path.slice(path.lastIndexOf("/") + 1).replaceAll("-", "")}"`;
    const response = await fetchWithDeadline(`${apiBaseUrl()}${path}`, { headers: { ...headers, "If-None-Match": entityTag }, cache: "no-store" }, timeoutMs);
    if (!(await isFound(response))) return null;
    await response.body?.cancel();
    return "";
  });
  if (found === null) {
    dropPhotoCopies(path);
    return withoutPhoto(404);
  }

  const format = acceptedFormat(request.headers.get("Accept"));
  const make = async () => {
    const response = await fetchWithDeadline(`${apiBaseUrl()}${path}`, { headers, cache: "no-store" }, timeoutMs);
    const type = await photoType(response);
    if (!type) return null;
    const photo = new Uint8Array(await response.arrayBuffer());
    const bytes = await resizePhoto(photo, width, format, publicPhotoQuality(width));
    return bytes ? { bytes, contentType: `image/${format}` } : { bytes: photo, contentType: type };
  };
  const copy = await photoCopy(path, `${width}.${format}`, () => withResizeSlot(make));
  if (!copy) return withoutPhoto(404);

  return new Response(copy.bytes, {
    headers: { ...foundHeaders, "Content-Type": copy.contentType, "Content-Length": String(copy.bytes.byteLength), Vary: "Accept" },
  });
}

/** The smallest format the browser reads. */
function acceptedFormat(accept: string | null): PhotoFormat {
  if (accept?.includes("image/avif")) return "avif";
  if (accept?.includes("image/webp")) return "webp";
  return "jpeg";
}

/** Streams the photo as uploaded. Waits only for the API's response headers; the image may take longer. */
async function original(request: Request, path: string): Promise<Response> {
  const headers: Record<string, string> = { Accept: "image/*", ...forwardedFor(request.headers) };
  const ifNoneMatch = request.headers.get("If-None-Match");
  if (ifNoneMatch) headers["If-None-Match"] = ifNoneMatch;

  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), timeoutMs);
  let upstream: Response;
  try {
    upstream = await fetchFromApi(`${apiBaseUrl()}${path}`, { headers, cache: "no-store", signal: controller.signal });
  } finally {
    clearTimeout(timer);
  }

  const etag = upstream.headers.get("ETag");
  if (upstream.status === 304) {
    return new Response(null, { status: 304, headers: { ...foundHeaders, ...(etag ? { ETag: etag } : {}) } });
  }

  const type = await photoType(upstream);
  if (!type) return withoutPhoto(404);

  const length = upstream.headers.get("Content-Length");
  return new Response(upstream.body, {
    headers: {
      ...foundHeaders,
      "Content-Type": type,
      ...(length ? { "Content-Length": length } : {}),
      ...(etag ? { ETag: etag } : {}),
    },
  });
}
