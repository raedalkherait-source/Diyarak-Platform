import { afterEach, describe, expect, it, vi } from "vitest";
import { fittedSize, longestSide, shrinkPhoto, smallEnoughBytes } from "@/lib/shrinkPhoto";

/** A browser that reads any file as a photo of this size and writes copies of `copyBytes`. */
function browser(width: number, height: number, { copyBytes = 1000, noise = false, copyType = "image/jpeg" } = {}) {
  const drawn: number[][] = [];
  const close = vi.fn();
  const read = vi.fn(async (_file: File, _options: ImageBitmapOptions) => ({ width, height, close }));
  vi.stubGlobal("createImageBitmap", read);
  vi.stubGlobal("document", {
    createElement: () => ({
      getContext: () => ({
        fillRect: () => undefined,
        drawImage: (_photo: unknown, ...box: number[]) => drawn.push(box),
        getImageData: () => ({ data: Uint8ClampedArray.from({ length: 256 }, (_, i) => (noise ? (i * 37) % 256 : [200, 100, 50, 255][i % 4]!)) }),
      }),
      toBlob: (done: (blob: Blob) => void) => done(new Blob([new Uint8Array(copyBytes)], { type: copyType })),
    }),
  });
  return { drawn, close, read };
}

const photo = (bytes: number) => new File([new Uint8Array(bytes)], "camera.jpg", { type: "image/jpeg" });
const large = smallEnoughBytes + 1;

describe("fittedSize", () => {
  it("keeps the shape and never enlarges", () => {
    expect(fittedSize(4000, 3000)).toEqual({ width: longestSide, height: 1536 });
    expect(fittedSize(3000, 4000)).toEqual({ width: 1536, height: longestSide });
    expect(fittedSize(1200, 800)).toEqual({ width: 1200, height: 800 });
    expect(fittedSize(20000, 1)).toEqual({ width: longestSide, height: 1 });
  });
});

describe("shrinkPhoto", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("uploads a smaller JPEG, turned upright", async () => {
    const { drawn, close, read } = browser(4000, 3000);
    const copy = await shrinkPhoto(photo(large));
    expect(copy).toMatchObject({ size: 1000, name: "camera.jpg", type: "image/jpeg" });
    expect(drawn).toEqual([[0, 0, longestSide, 1536]]);
    expect(read.mock.calls[0]![1]).toEqual({ imageOrientation: "from-image" });
    expect(close).toHaveBeenCalledOnce();
  });

  it("shrinks a small file with long sides, and a heavy file that fits", async () => {
    browser(4000, 3000);
    expect((await shrinkPhoto(photo(5000))).size).toBe(1000);
    browser(1600, 1200);
    expect((await shrinkPhoto(photo(large))).size).toBe(1000);
  });

  it.each([
    ["small already", smallEnoughBytes, () => browser(1600, 1200)],
    ["not smaller as a copy", large, () => browser(4000, 3000, { copyBytes: large })],
    ["in a browser that hides canvases", large, () => browser(4000, 3000, { noise: true })],
    ["in a browser that writes no JPEG", large, () => browser(4000, 3000, { copyType: "image/png" })],
    ["that the browser cannot read", large, () => vi.stubGlobal("createImageBitmap", async () => { throw new Error("no photo"); })],
    ["in an old browser", large, () => vi.stubGlobal("createImageBitmap", undefined)],
  ])("uploads the file itself when it is %s", async (_case, bytes, open) => {
    open();
    const file = photo(bytes);
    expect(await shrinkPhoto(file)).toBe(file);
  });
});
