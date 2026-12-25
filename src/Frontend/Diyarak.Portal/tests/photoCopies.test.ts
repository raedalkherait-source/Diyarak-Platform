import { randomUUID } from "node:crypto";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { PhotoCopy } from "@/lib/photoCopies";

let copies: typeof import("@/lib/photoCopies");

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ["performance"] });
  vi.resetModules();
  copies = await import("@/lib/photoCopies");
});

afterEach(() => {
  vi.useRealTimers();
});

function make(bytes = 10) {
  return vi.fn(async (): Promise<PhotoCopy | null> => ({ bytes: new Uint8Array(bytes), contentType: "image/avif" }));
}

/** Whether a photo's copy is still kept: asking for it then makes nothing. */
async function isKept(photo: string, size = "360.avif"): Promise<boolean> {
  const again = make();
  await copies.photoCopy(photo, size, again);
  return again.mock.calls.length === 0;
}

describe("resized photo copies", () => {
  it("are made once for each size, also for visitors who ask at the same time", async () => {
    const first = make();
    const results = await Promise.all([copies.photoCopy("a", "360.avif", first), copies.photoCopy("a", "360.avif", first)]);
    expect(first).toHaveBeenCalledOnce();
    expect(results[0]).toBe(results[1]);
    expect(await copies.photoCopy("a", "360.avif", make())).toBe(results[0]);

    const other = make();
    await copies.photoCopy("a", "640.avif", other);
    expect(other).toHaveBeenCalledOnce();
  });

  it("are tried again after a failure or a missing photo", async () => {
    await expect(copies.photoCopy("a", "360.avif", () => Promise.reject(new Error("down")))).rejects.toThrow("down");
    expect(await copies.photoCopy("a", "360.avif", async () => null)).toBeNull();
    expect(await isKept("a")).toBe(false);
  });

  it("are dropped together", async () => {
    await copies.photoCopy("a", "360.avif", make());
    await copies.photoCopy("a", "640.webp", make());
    await copies.photoCopy("b", "360.avif", make());

    copies.dropPhotoCopies("a");
    copies.dropPhotoCopies("unknown");

    expect(await isKept("b")).toBe(true);
    expect(await isKept("a", "360.avif")).toBe(false);
    expect(await isKept("a", "640.webp")).toBe(false);
  });

  it("stay within the memory limit by dropping the photos used longest ago", async () => {
    const megabyte = 1024 * 1024;
    const photos = Array.from({ length: copies.maximumKeptBytes / megabyte }, () => randomUUID());
    for (const photo of photos) await copies.photoCopy(photo, "360.avif", make(megabyte));
    expect(await isKept(photos[0]!)).toBe(true);

    await copies.photoCopy("one more", "360.avif", make(megabyte));

    // The first was used again since, so the second went.
    expect(await isKept(photos[0]!)).toBe(true);
    expect(await isKept(photos[2]!)).toBe(true);
    expect(await isKept("one more")).toBe(true);
    expect(await isKept(photos[1]!)).toBe(false);
  });

  it("make room again when they are dropped", async () => {
    const megabyte = 1024 * 1024;
    await copies.photoCopy("kept", "360.avif", make());
    for (let i = 0; i < 200; i++) {
      await copies.photoCopy("ended", "360.avif", make(megabyte));
      copies.dropPhotoCopies("ended");
    }
    expect(await isKept("kept")).toBe(true);
  });

  it("do not include photos too large to be a resized copy", async () => {
    await copies.photoCopy("large", "360.avif", make(1024 * 1024 + 1));
    expect(await isKept("large")).toBe(false);
  });

  it("are dropped when nobody has used the photo for an hour", async () => {
    await copies.photoCopy("a", "360.avif", make());
    vi.advanceTimersByTime(59 * 60 * 1000);
    await copies.photoCopy("b", "360.avif", make());
    expect(await isKept("a")).toBe(true);

    vi.advanceTimersByTime(60 * 60 * 1000);
    await copies.photoCopy("c", "360.avif", make());
    expect(await isKept("a")).toBe(false);
  });
});
