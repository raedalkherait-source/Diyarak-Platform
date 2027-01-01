import sharp from "sharp";
import { describe, expect, it } from "vitest";
import { photoFingerprint } from "@/lib/photoFingerprint";

/** Large overlapping surfaces that differ with the seed, as in rooms. */
async function scene(seed: number): Promise<Buffer> {
  let state = seed * 7919;
  const next = () => (state = (state * 48271) % 2147483647) / 2147483647;
  const surfaces = Array.from({ length: 8 }, () =>
    `<rect x="${next() * 1200}" y="${next() * 800}" width="${200 + next() * 800}" height="${200 + next() * 600}" fill="hsl(${Math.round(next() * 360)},50%,${Math.round(next() * 100)}%)"/>`).join("");
  return sharp(Buffer.from(`<svg xmlns="http://www.w3.org/2000/svg" width="1600" height="1200"><rect width="1600" height="1200" fill="#999"/>${surfaces}</svg>`)).jpeg({ quality: 90 }).toBuffer();
}

const difference = (one: string, other: string) =>
  (BigInt(`0x${one}`) ^ BigInt(`0x${other}`)).toString(2).replaceAll("0", "").length;

describe("the fingerprint of a photo (ADR-0313)", () => {
  it("stays almost the same for copies, and not for other photos", async () => {
    const original = await scene(7);
    const mark = (await photoFingerprint(original))!;
    expect(mark).toMatch(/^[0-9a-f]{16}$/);
    for (const copy of [
      await sharp(original).resize(400).jpeg({ quality: 50 }).toBuffer(),
      await sharp(original).resize(640).webp({ quality: 60 }).toBuffer(),
      await sharp(original).png().toBuffer(),
      await sharp(original).rotate(270).withMetadata({ orientation: 6 }).jpeg().toBuffer(),
    ]) expect(difference(mark, (await photoFingerprint(copy))!)).toBeLessThanOrEqual(6);

    for (const seed of [8, 9, 10, 11]) expect(difference(mark, (await photoFingerprint(await scene(seed)))!)).toBeGreaterThan(12);
  });

  it("is none for a plain surface and for what is no photo", async () => {
    expect(await photoFingerprint(await sharp({ create: { width: 300, height: 200, channels: 3, background: "#eee" } }).jpeg().toBuffer())).toBeNull();
    expect(await photoFingerprint(new Uint8Array([1, 2, 3]))).toBeNull();
  });
});
