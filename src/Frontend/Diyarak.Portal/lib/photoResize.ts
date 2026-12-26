import sharp, { type Sharp } from "sharp";

/** Photos are at most 10 MiB (ListingPhoto.MaximumSizeBytes); anything larger is not resized. */
const maximumResizedBytes = 10 * 1024 * 1024;

/**
 * Photos uploaded before the API limited pixels (ADR-0104) can hold hundreds of millions of them.
 * JPEG and WebP are decoded at a fraction of their size, so a 50-megapixel photo takes under 20 MB
 * to resize. PNG is decoded whole, at about 3 bytes a pixel, so it is resized up to 12 megapixels
 * (4000 × 3000). Larger photos are sent as they are, not decoded (ADR-0103).
 */
export const maximumResizedPixels = 50_000_000;
export const maximumResizedPngPixels = 12_000_000;

/**
 * A copy is at most this many times taller than wide. Photos and phone screenshots are below it.
 * Without it, a strip of 2215 × 22570 pixels took 650 MB and 9 seconds to compress at 1600 wide.
 */
const maximumHeightPerWidth = 3;

/** Photos resized at a time in this process, so a page of 30 photos cannot take all memory and CPU. */
const maximumConcurrentResizes = 2;

// Next bundles routes apart, each with its own copy of this module. The slots live on globalThis,
// so that the limit holds for the process.
const holder = globalThis as typeof globalThis & { [key: symbol]: { running: number; waiting: (() => void)[] } | undefined };
const slots = (holder[Symbol.for("diyarak.photoResizes")] ??= { running: 0, waiting: [] });

/**
 * Runs `work` when its turn comes. Read the original in there as well, with a deadline: photos that
 * wait then take no memory, and a slow API does not keep the others waiting for long.
 */
export async function withResizeSlot<T>(work: () => Promise<T>): Promise<T> {
  if (slots.running >= maximumConcurrentResizes) await new Promise<void>((resolve) => slots.waiting.push(resolve));
  slots.running++;
  try {
    return await work();
  } finally {
    slots.running--;
    slots.waiting.shift()?.();
  }
}

export type PhotoFormat = "avif" | "webp" | "jpeg";

/**
 * Turns a photo into one of the given width, upright and without metadata. Never enlarges, and
 * makes very tall photos narrower than that.
 * Returns null when the bytes cannot be read as an image or are too large to decode, so the caller
 * can send the original. Call it in {@link withResizeSlot}.
 */
export async function resizePhoto(
  original: Uint8Array,
  width: number,
  format: PhotoFormat,
  quality: number,
): Promise<Uint8Array<ArrayBuffer> | null> {
  if (original.byteLength > maximumResizedBytes) return null;
  try {
    // Reads the header only.
    const { format: originalFormat } = await sharp(original).metadata();
    const limitInputPixels = originalFormat === "png" ? maximumResizedPngPixels : maximumResizedPixels;
    const image = sharp(original, { failOn: "error", limitInputPixels, sequentialRead: true })
      .rotate()
      .resize({ width, height: width * maximumHeightPerWidth, fit: "inside", withoutEnlargement: true });
    return Uint8Array.from(await encode(image, format, quality).toBuffer());
  } catch {
    return null;
  }
}

/**
 * `quality` is WebP's. AVIF looks the same at a lower number, converted as Next's optimizer does.
 * AVIF's `effort` decides how long visitors wait after a restart: 3 took 5 to 9 times as long as 0
 * for files up to about an eighth smaller (ADR-0151).
 */
function encode(image: Sharp, format: PhotoFormat, quality: number): Sharp {
  if (format === "avif") return image.avif({ quality: Math.round((quality * 50) / 80), effort: 0 });
  if (format === "webp") return image.webp({ quality });
  // JPEG has no transparency, and would show it as black.
  return image.flatten({ background: "#fff" }).jpeg({ quality, mozjpeg: true });
}
