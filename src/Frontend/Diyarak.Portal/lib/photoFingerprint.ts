import sharp from "sharp";
import { maximumResizedPixels, maximumResizedPngPixels, withResizeSlot } from "@/lib/photoResize";

const side = 32;
const waves = 8;
/** A wall, or a black photo: its bits are noise, and it would look like every other one. */
const minimumContrast = 4;

const cosines = Array.from({ length: waves }, (_, wave) =>
  Array.from({ length: side }, (_, at) => Math.cos(((2 * at + 1) * (wave + 1) * Math.PI) / (2 * side))));

/**
 * How a photo looks, as 16 hexadecimal digits, for the API to find copies of it (ADR-0313): whether each of its 64 broadest
 * waves is above the middle one. That stays almost the same when the photo is made smaller or compressed again.
 * Returns null for a plain surface and for what cannot be read: a photo is never refused for that.
 */
export function photoFingerprint(photo: Uint8Array): Promise<string | null> {
  return withResizeSlot(async () => {
    try {
      const { format } = await sharp(photo).metadata();
      const limitInputPixels = format === "png" ? maximumResizedPngPixels : maximumResizedPixels;
      const pixels = await sharp(photo, { limitInputPixels, sequentialRead: true })
        .rotate()
        .flatten({ background: "#fff" })
        .greyscale()
        .resize(side, side, { fit: "fill" })
        .raw()
        .toBuffer();
      return fingerprintOf(pixels);
    } catch {
      return null;
    }
  });
}

function fingerprintOf(pixels: Uint8Array): string | null {
  const mean = pixels.reduce((sum, pixel) => sum + pixel, 0) / pixels.length;
  const contrast = Math.sqrt(pixels.reduce((sum, pixel) => sum + (pixel - mean) ** 2, 0) / pixels.length);
  if (contrast < minimumContrast) return null;

  const strengths = cosines.flatMap((down) =>
    cosines.map((across) => {
      let sum = 0;
      for (let y = 0; y < side; y++) for (let x = 0; x < side; x++) sum += down[y]! * across[x]! * pixels[y * side + x]!;
      return sum;
    }));
  const sorted = [...strengths].sort((a, b) => a - b);
  const middle = (sorted[31]! + sorted[32]!) / 2;
  const bits = strengths.map((strength) => (strength > middle ? "1" : "0")).join("");
  return (bits.match(/.{4}/g) ?? []).map((four) => parseInt(four, 2).toString(16)).join("");
}
