import { readFileSync } from "node:fs";
import { join } from "node:path";
import sharp from "sharp";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";

const getSessionToken = vi.fn<() => Promise<string | undefined>>();
vi.mock("@/lib/session", () => ({ getSessionToken }));
vi.mock("@/lib/managementApi", () => ({ apiBaseUrl: () => "http://api.test" }));

const { GET: ownerPhoto } = await import("@/app/my/photo/[listingId]/[photoId]/route");
const { GET: moderatorPhoto } = await import("@/app/admin/photo/[listingId]/[photoId]/route");
const { photoGridSizes, previewSources, previewWidths, requestedWidth } = await import("@/lib/photoPreview");
const { maximumResizedPixels, maximumResizedPngPixels } = await import("@/lib/photoResize");

const portal = join(__dirname, "..");
const listingId = "042ecc0e-8025-4104-948b-3d89c06756ed";
const photoId = "6a6f6b7d-c88c-4ddb-af4d-baf524f151e0";
const fetchMock = vi.fn<typeof fetch>();

let camera: Buffer;
let sideways: Buffer;

beforeAll(async () => {
  // A phone-sized photo full of noise, so it compresses like a real one.
  const noise = Buffer.alloc(2400 * 1800 * 3);
  for (let i = 0; i < noise.length; i++) noise[i] = (i * 2654435761) >>> 24;
  camera = await sharp(noise, { raw: { width: 2400, height: 1800, channels: 3 } })
    .jpeg({ quality: 90 })
    .withExif({ IFD0: { Artist: "owner name" } })
    .toBuffer();
  // Stored landscape, taken in portrait: EXIF orientation 6 turns it upright.
  sideways = await sharp({ create: { width: 300, height: 200, channels: 3, background: "#7a5" } })
    .jpeg()
    .withMetadata({ orientation: 6 })
    .toBuffer();
});

function get(handler: typeof ownerPhoto, query = "", ids = { listingId, photoId }): Promise<Response> {
  return handler(new Request(`http://portal.test/my/photo/${ids.listingId}/${ids.photoId}${query}`, { headers: { "X-Forwarded-For": "203.0.113.7" } }), {
    params: Promise.resolve(ids),
  });
}

function photo(bytes: Uint8Array, type = "image/jpeg"): Response {
  return new Response(new Uint8Array(bytes), { headers: { "Content-Type": type } });
}

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  getSessionToken.mockReset().mockResolvedValue("token-1");
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("private photo previews", () => {
  it("answer a small upright WebP without metadata, cached privately", async () => {
    fetchMock.mockResolvedValue(photo(camera));

    const response = await get(ownerPhoto, "?w=320");

    expect(response.status).toBe(200);
    expect(response.headers.get("Content-Type")).toBe("image/webp");
    expect(response.headers.get("Cache-Control")).toBe("private, max-age=86400");
    const [url, init] = fetchMock.mock.calls[0]!;
    expect(url).toBe(`http://api.test/api/market/listings/${listingId}/photos/${photoId}/content`);
    const sent = init?.headers as Record<string, string>;
    expect(sent.Authorization).toBe("Bearer token-1");
    expect(sent["X-Forwarded-For"]).toBe("203.0.113.7");

    const body = Buffer.from(await response.arrayBuffer());
    expect(Number(response.headers.get("Content-Length"))).toBe(body.byteLength);
    const meta = await sharp(body).metadata();
    expect([meta.format, meta.width, meta.height]).toEqual(["webp", 320, 240]);
    expect(meta.exif).toBeUndefined();
    expect(body.byteLength * 20).toBeLessThan(camera.byteLength);
  });

  it("turn photos upright and never enlarge them", async () => {
    fetchMock.mockResolvedValue(photo(sideways));

    const meta = await sharp(Buffer.from(await (await get(ownerPhoto, "?w=640")).arrayBuffer())).metadata();

    expect([meta.width, meta.height]).toEqual([200, 300]);
  });

  it("send the original, uncached, without a width or when it cannot be read as an image", async () => {
    fetchMock.mockResolvedValueOnce(photo(camera));
    const original = await get(ownerPhoto);
    expect(original.headers.get("Content-Type")).toBe("image/jpeg");
    expect(original.headers.get("Cache-Control")).toBe("private, no-store");
    expect(Buffer.from(await original.arrayBuffer()).equals(camera)).toBe(true);

    const broken = new TextEncoder().encode("not an image");
    fetchMock.mockResolvedValueOnce(photo(broken, "image/png"));
    const fallback = await get(ownerPhoto, "?w=320");
    expect(fallback.status).toBe(200);
    expect(fallback.headers.get("Content-Type")).toBe("image/png");
    expect(fallback.headers.get("Cache-Control")).toBe("private, no-store");
    expect(new Uint8Array(await fallback.arrayBuffer())).toEqual(broken);
  });

  it("send photos above the pixel limit as they are, without decoding them", async () => {
    const white = (height: number) => sharp({ create: { width: 10_000, height, channels: 3, background: "#fff" } });
    // Under 1 MB on disk, yet more pixels than the limits.
    const hugePng = await white(maximumResizedPixels / 10_000 + 1).png({ compressionLevel: 9 }).toBuffer();
    const largePng = await white(maximumResizedPngPixels / 10_000 + 1).png({ compressionLevel: 9 }).toBuffer();
    const largeJpeg = await white(maximumResizedPngPixels / 10_000 + 1).jpeg().toBuffer();
    const hugeJpeg = await white(maximumResizedPixels / 10_000 + 1).jpeg().toBuffer();
    expect(hugePng.byteLength).toBeLessThan(1024 * 1024);

    const types = [];
    for (const [bytes, type] of [[hugePng, "image/png"], [largePng, "image/png"], [largeJpeg, "image/jpeg"], [hugeJpeg, "image/jpeg"]] as const) {
      fetchMock.mockResolvedValueOnce(photo(bytes, type));
      const response = await get(ownerPhoto, "?w=320");
      types.push(`${response.headers.get("Content-Type")}; ${response.headers.get("Cache-Control")}`);
    }

    // A PNG above 12 megapixels is sent as it is; a JPEG of that size is decoded cheaply and resized.
    expect(types).toEqual([
      "image/png; private, no-store",
      "image/png; private, no-store",
      "image/webp; private, max-age=86400",
      "image/jpeg; private, no-store",
    ]);
  });

  it("answer every preview when a page asks for many at once, reading two photos at a time", async () => {
    let started = 0;
    const answers: (() => void)[] = [];
    fetchMock.mockImplementation(async () => {
      started++;
      await new Promise<void>((resolve) => answers.push(resolve));
      return photo(camera);
    });

    const page = Promise.all(Array.from({ length: 6 }, () => get(ownerPhoto, "?w=320")));
    await vi.waitFor(() => expect(started).toBe(2));
    await new Promise((resolve) => setTimeout(resolve, 30));
    expect(started).toBe(2);

    const api = setInterval(() => answers.splice(0).forEach((answer) => answer()), 1);
    expect((await page).map((r) => r.headers.get("Content-Type"))).toEqual(Array(6).fill("image/webp"));
    clearInterval(api);
  });

  it("answer 503, not kept by the browser, when the API cannot be reached", async () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    fetchMock.mockRejectedValue(new TypeError("fetch failed"));

    const response = await get(ownerPhoto, "?w=320");

    expect(response.status).toBe(503);
    expect(response.headers.get("Cache-Control")).toBe("no-store");
  });

  it("refuse other widths, bad ids and visitors without a session before asking the API", async () => {
    expect((await get(ownerPhoto, "?w=1000")).status).toBe(400);
    expect((await get(ownerPhoto, "?w=")).status).toBe(400);
    expect((await get(ownerPhoto, "?w=320", { listingId: "x", photoId })).status).toBe(404);
    getSessionToken.mockResolvedValue(undefined);
    expect((await get(ownerPhoto, "?w=320")).status).toBe(404);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("answer 404 when the API refuses, and read moderators' photos from the moderation route", async () => {
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 404 }));
    expect((await get(ownerPhoto, "?w=320")).status).toBe(404);

    fetchMock.mockResolvedValueOnce(photo(camera));
    const response = await get(moderatorPhoto, "?w=640");
    expect(response.headers.get("Content-Type")).toBe("image/webp");
    expect(fetchMock.mock.calls[1]![0]).toBe(`http://api.test/api/moderation/listings/${listingId}/photos/${photoId}/content`);
    expect((await sharp(Buffer.from(await response.arrayBuffer())).metadata()).width).toBe(640);
  });
});

describe("photo grid sources", () => {
  it("offer both preview widths and read only those back", () => {
    expect(previewSources("/my/photo/a/b")).toEqual({
      src: "/my/photo/a/b?w=320",
      srcSet: "/my/photo/a/b?w=320 320w, /my/photo/a/b?w=640 640w",
    });
    expect(requestedWidth(new URLSearchParams("w=640"), previewWidths)).toBe(640);
    expect(requestedWidth(new URLSearchParams(""), previewWidths)).toBeNull();
    expect(requestedWidth(new URLSearchParams("w=640.0"), previewWidths)).toBe("invalid");
  });

  it("are used by the owner's and the moderator's photo grids", () => {
    for (const page of [["components", "OwnerPhotos.tsx"], ["app", "admin", "listings", "[id]", "page.tsx"], ["app", "admin", "projects", "page.tsx"], ["app", "admin", "contractors", "page.tsx"]]) {
      const source = readFileSync(join(portal, ...page), "utf8");
      expect(source).toMatch(/<img \{\.\.\.previewSources\(/);
      expect(source).toContain("sizes={photoGridSizes}");
    }
    expect(photoGridSizes).toBe("(max-width: 400px) 82vw, 200px");
  });
});
