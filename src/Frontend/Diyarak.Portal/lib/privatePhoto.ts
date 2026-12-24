import { NextResponse } from "next/server";
import sharp from "sharp";
import { isListingId } from "@/lib/contact";
import { apiBaseUrl } from "@/lib/managementApi";
import { previewWidth, type PreviewWidth } from "@/lib/photoPreview";
import { getSessionToken } from "@/lib/session";

/** Photos are at most 10 MiB (ListingPhoto.MaximumSizeBytes); anything larger is not resized. */
const maximumResizedBytes = 10 * 1024 * 1024;

/**
 * Uploads are not limited in pixels, and a small PNG can hold hundreds of millions of them. JPEG
 * and WebP are decoded at a fraction of their size, so a 50-megapixel photo takes under 20 MB to
 * resize. PNG is decoded whole, at about 3 bytes a pixel, so it is resized up to 12 megapixels
 * (4000 × 3000). Larger photos are sent as they are, not decoded (ADR-0103).
 */
export const maximumResizedPixels = 50_000_000;
export const maximumResizedPngPixels = 12_000_000;

/** Resizes at a time in this process, so a page of 30 photos cannot take all memory and CPU. */
const maximumConcurrentResizes = 2;
let running = 0;
const waiting: (() => void)[] = [];

async function withResizeSlot<T>(work: () => Promise<T>): Promise<T> {
  if (running >= maximumConcurrentResizes) await new Promise<void>((resolve) => waiting.push(resolve));
  running++;
  try {
    return await work();
  } finally {
    running--;
    waiting.shift()?.();
  }
}

const noStore = { "Cache-Control": "no-store" };
const notFound = () => new NextResponse(null, { status: 404, headers: noStore });

/**
 * Turns a photo into a WebP of the given width, upright and without metadata. Never enlarges.
 * Returns null when the bytes cannot be read as an image or are too large to decode, so the caller
 * can send the original.
 */
export async function resizePhoto(original: Uint8Array, width: PreviewWidth): Promise<Uint8Array<ArrayBuffer> | null> {
  if (original.byteLength > maximumResizedBytes) return null;
  try {
    const preview = await withResizeSlot(async () => {
      // Reads the header only.
      const { format } = await sharp(original).metadata();
      const limitInputPixels = format === "png" ? maximumResizedPngPixels : maximumResizedPixels;
      return sharp(original, { failOn: "error", limitInputPixels, sequentialRead: true })
        .rotate()
        .resize({ width, withoutEnlargement: true })
        .webp({ quality: 75 })
        .toBuffer();
    });
    return Uint8Array.from(preview);
  } catch {
    return null;
  }
}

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
  const width = previewWidth(new URL(request.url).searchParams);
  if (width === "invalid") return new NextResponse(null, { status: 400, headers: noStore });

  const token = await getSessionToken();
  if (!token || !isListingId(listingId) || !isListingId(photoId)) return notFound();

  const response = await fetch(`${apiBaseUrl()}${apiPath(listingId, photoId)}`, {
    headers: { Authorization: `Bearer ${token}` },
    cache: "no-store",
  });
  if (!response.ok || !response.body) return notFound();

  const contentType = response.headers.get("Content-Type") ?? "application/octet-stream";
  if (width === null)
    return new NextResponse(response.body, { headers: { "Content-Type": contentType, "Cache-Control": "private, no-store" } });

  const original = new Uint8Array(await response.arrayBuffer());
  const preview = await resizePhoto(original, width);
  if (!preview)
    return new NextResponse(original, { headers: { "Content-Type": contentType, "Cache-Control": "private, no-store" } });

  return new NextResponse(preview, {
    headers: {
      "Content-Type": "image/webp",
      "Content-Length": String(preview.byteLength),
      "Cache-Control": "private, max-age=86400",
    },
  });
}
