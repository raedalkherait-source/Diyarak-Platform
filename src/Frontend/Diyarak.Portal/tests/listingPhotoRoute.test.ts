import { randomUUID } from "node:crypto";
import { existsSync, readFileSync } from "node:fs";
import { join } from "node:path";
import sharp from "sharp";
import { afterEach, beforeAll, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/managementApi", () => ({ apiBaseUrl: () => "http://api.test" }));
vi.mock("next/cache", () => ({ revalidateTag: vi.fn() }));

const { GET } = await import("@/app/media/listings/[listingId]/photos/[photoId]/route");
const { cardPhotoSizes, fullScreenPhotoSizes, galleryPhotoSizes, publicPhotoQuality, publicPhotoWidths } = await import("@/lib/photoPreview");
const { resizePhoto } = await import("@/lib/photoResize");
const { publicAnswerLifetimeMs, refreshPublicPages } = await import("@/lib/publicCache");
const { default: photoLoader } = await import("@/lib/photoLoader");
// @ts-expect-error -- next.config.mjs is plain JavaScript without type declarations.
const nextConfig = (await import("../next.config.mjs")).default as Record<string, unknown>;

const portal = join(__dirname, "..");
const listingId = "042ecc0e-8025-4104-948b-3d89c06756ed";
const chrome = "image/avif,image/webp,image/apng,image/*,*/*;q=0.8";
const fetchMock = vi.fn<typeof fetch>();

let camera: Buffer;
let photoId: string;

beforeAll(async () => {
  // Stored landscape, taken in portrait: EXIF orientation 6 turns it upright.
  camera = await sharp({ create: { width: 1200, height: 800, channels: 3, background: "#7a5" } })
    .jpeg()
    .withExif({ IFD0: { Artist: "owner name" } })
    .withMetadata({ orientation: 6 })
    .toBuffer();
});

beforeEach(() => {
  // Answers and copies are kept between requests, so each test has a photo of its own.
  photoId = randomUUID();
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

function get(query = "", headers: Record<string, string> = {}, ids: { listingId: string; photoId: string } = { listingId, photoId }): Promise<Response> {
  return GET(new Request(`http://portal.test/media/listings/${ids.listingId}/photos/${ids.photoId}${query}`, { headers }), {
    params: Promise.resolve(ids),
  });
}

/** An API that has the photo while `state.isPublic`, and answers 304 to a visitor who has it already. */
function photoApi(photo: () => Buffer = () => camera) {
  const state = { isPublic: true, checks: 0, downloads: 0 };
  fetchMock.mockImplementation(async (_url, init) => {
    if (!state.isPublic) return new Response('{"code":"market.listing_photo.not_found"}', { status: 404 });
    if ((init?.headers as Record<string, string>)["If-None-Match"] === `"${photoId.replaceAll("-", "")}"`) {
      state.checks++;
      return new Response(null, { status: 304 });
    }
    state.downloads++;
    return new Response(new Uint8Array(photo()), { headers: { "Content-Type": "image/jpeg" } });
  });
  return state;
}

async function image(response: Response) {
  return sharp(Buffer.from(await response.arrayBuffer())).metadata();
}

describe("listing photo route", () => {
  it("streams the original from the API address it reads at run time, for the visitor's browser to keep", async () => {
    fetchMock.mockResolvedValue(
      new Response(new Uint8Array([0xff, 0xd8, 0xff]), {
        headers: { "Content-Type": "image/jpeg", "Content-Length": "3", ETag: '"6a6f"' },
      }),
    );

    const response = await get("", { "X-Forwarded-For": "198.51.100.1, 203.0.113.7" });

    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, init] = fetchMock.mock.calls[0]!;
    expect(url).toBe(`http://api.test/api/market/public/listings/${listingId}/photos/${photoId}`);
    expect((init?.headers as Record<string, string>)["X-Forwarded-For"]).toBe("203.0.113.7");
    expect(response.status).toBe(200);
    expect(new Uint8Array(await response.arrayBuffer())).toEqual(new Uint8Array([0xff, 0xd8, 0xff]));
    expect(response.headers.get("Content-Type")).toBe("image/jpeg");
    expect(response.headers.get("Content-Length")).toBe("3");
    expect(response.headers.get("ETag")).toBe('"6a6f"');
    // Not in shared caches, which would go on serving it after the listing has ended.
    expect(response.headers.get("Cache-Control")).toBe("private, max-age=31536000, immutable");
    expect(response.headers.get("Cross-Origin-Resource-Policy")).toBe("same-origin");
  });

  it("passes revalidation through, so a cached photo is not downloaded again", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 304, headers: { ETag: '"6a6f"' } }));

    const response = await get("", { "If-None-Match": '"6a6f"' });

    const sent = fetchMock.mock.calls[0]?.[1]?.headers as Record<string, string>;
    expect(sent["If-None-Match"]).toBe('"6a6f"');
    expect(response.status).toBe(304);
    expect(response.headers.get("ETag")).toBe('"6a6f"');
  });

  it("refuses invalid ids and widths without calling the API", async () => {
    expect((await get("", {}, { listingId: "../../account", photoId })).status).toBe(404);
    expect((await get("", {}, { listingId, photoId: "x" })).status).toBe(404);
    for (const query of ["?w=", "?w=1000", "?w=640.0", "?w=99999"]) expect((await get(query)).status).toBe(400);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    ["missing", () => new Response("{}", { status: 404, headers: { "Content-Type": "application/problem+json" } }), 404],
    ["not an image", () => new Response("<html>", { status: 200, headers: { "Content-Type": "text/html" } }), 404],
    ["failing", () => new Response(null, { status: 500 }), 503],
    ["over the visitor's limit", () => new Response(null, { status: 429 }), 503],
  ])("does not cache a photo the API reports as %s", async (_, upstream, status) => {
    fetchMock.mockImplementation(async () => upstream());

    for (const query of ["", "?w=640"]) {
      const response = await get(query);

      expect(response.status).toBe(status);
      expect(response.headers.get("Cache-Control")).toBe("no-store");
      expect(await response.text()).toBe("");
    }
  });

  it("answers 503 without caching when the API cannot be reached", async () => {
    fetchMock.mockRejectedValue(new TypeError("fetch failed"));

    for (const query of ["", "?w=640"]) {
      const response = await get(query);

      expect(response.status).toBe(503);
      expect(response.headers.get("Cache-Control")).toBe("no-store");
      expect(response.headers.get("Retry-After")).toBe("5");
    }
  });
});

describe("resized listing photos", () => {
  it.each([
    ["AVIF", chrome, "image/avif", "heif"],
    ["WebP", "image/webp,*/*", "image/webp", "webp"],
    ["JPEG", "*/*", "image/jpeg", "jpeg"],
  ])("are answered as %s, upright and without metadata, to a browser that reads it", async (_, accept, contentType, format) => {
    photoApi();

    const response = await get("?w=360", { Accept: accept, "X-Forwarded-For": "203.0.113.7" });

    expect(response.status).toBe(200);
    expect(response.headers.get("Content-Type")).toBe(contentType);
    expect(response.headers.get("Vary")).toBe("Accept");
    expect(response.headers.get("Cache-Control")).toBe("private, max-age=31536000, immutable");
    for (const [, init] of fetchMock.mock.calls) expect((init?.headers as Record<string, string>)["X-Forwarded-For"]).toBe("203.0.113.7");
    const length = Number(response.headers.get("Content-Length"));
    const meta = await image(response);
    expect([meta.format, meta.width, meta.height]).toEqual([format, 360, 540]);
    expect(meta.exif).toBeUndefined();
    expect(length).toBeLessThan(camera.byteLength);
  });

  it("are made once for everybody, and only the check is repeated after 30 seconds", async () => {
    vi.useFakeTimers({ toFake: ["performance"] });
    const api = photoApi();

    // Three visitors at the same moment, a fourth later, and one who spells the id in capitals.
    await Promise.all([1, 2, 3].map((n) => get("?w=360", { Accept: chrome, "X-Forwarded-For": `203.0.113.${n}` })));
    expect(api.downloads).toBe(1);
    const checks = api.checks;
    await get("?w=360", { Accept: chrome });
    await get("?w=360", { Accept: chrome }, { listingId: listingId.toUpperCase(), photoId: photoId.toUpperCase() });
    expect(api).toMatchObject({ checks, downloads: 1 });

    vi.advanceTimersByTime(publicAnswerLifetimeMs);
    expect((await get("?w=360", { Accept: chrome })).status).toBe(200);
    expect(api).toMatchObject({ checks: checks + 1, downloads: 1 });
  });

  it("stop within 30 seconds of the listing's end, and leave no copy behind", async () => {
    vi.useFakeTimers({ toFake: ["performance"] });
    const api = photoApi();
    expect((await get("?w=360")).status).toBe(200);

    api.isPublic = false;
    vi.advanceTimersByTime(publicAnswerLifetimeMs);
    const response = await get("?w=360");
    expect(response.status).toBe(404);
    expect(response.headers.get("Cache-Control")).toBe("no-store");

    // Had the copy been kept, no download would be needed.
    api.isPublic = true;
    refreshPublicPages();
    expect((await get("?w=360")).status).toBe(200);
    expect(api.downloads).toBe(2);
  });

  it("stop at once after a change made in the portal", async () => {
    const api = photoApi();
    expect((await get("?w=360")).status).toBe(200);

    api.isPublic = false;
    refreshPublicPages();

    expect((await get("?w=360")).status).toBe(404);
  });

  it("are not shown on an old answer while the API is down", async () => {
    vi.useFakeTimers({ toFake: ["performance"] });
    photoApi();
    expect((await get("?w=360")).status).toBe(200);

    fetchMock.mockRejectedValue(new TypeError("fetch failed"));
    expect((await get("?w=360")).status).toBe(200);
    vi.advanceTimersByTime(publicAnswerLifetimeMs);
    expect((await get("?w=360")).status).toBe(503);
  });

  it("cannot be read or dropped through another listing", async () => {
    const api = photoApi();
    expect((await get("?w=360")).status).toBe(200);

    fetchMock.mockImplementationOnce(async () => new Response(null, { status: 404 }));
    expect((await get("?w=360", {}, { listingId: randomUUID(), photoId })).status).toBe(404);

    expect((await get("?w=360")).status).toBe(200);
    expect(api.downloads).toBe(1);
  });

  it("are read from the API only when their turn to be resized comes, so waiting ones take no memory", async () => {
    let started = 0;
    const answers: (() => void)[] = [];
    fetchMock.mockImplementation(async (_url, init) => {
      if ("If-None-Match" in (init?.headers as Record<string, string>)) return new Response(null, { status: 304 });
      started++;
      await new Promise<void>((resolve) => answers.push(resolve));
      return new Response(new Uint8Array(camera), { headers: { "Content-Type": "image/jpeg" } });
    });

    const page = Promise.all(Array.from({ length: 6 }, () => get("?w=360", {}, { listingId, photoId: randomUUID() })));
    await vi.waitFor(() => expect(started).toBe(2));
    await new Promise((resolve) => setTimeout(resolve, 30));
    expect(started).toBe(2);

    const api = setInterval(() => answers.splice(0).forEach((answer) => answer()), 1);
    expect((await page).map((response) => response.status)).toEqual(Array(6).fill(200));
    clearInterval(api);
  });

  it("have one quality for each width, lower for thumbnails", async () => {
    expect(publicPhotoWidths.map(publicPhotoQuality)).toEqual([60, 60, 60, 70, 70, 70, 70, 70, 70, 75]);
    photoApi();

    const response = await get("?w=360", { Accept: "image/webp" });

    expect(new Uint8Array(await response.arrayBuffer())).toEqual(await resizePhoto(camera, 360, "webp", 70));
  });

  it("are narrower than asked when a photo is very tall, which would take too much memory", async () => {
    const strip = await sharp({ create: { width: 700, height: 7000, channels: 3, background: "#7a5" } }).jpeg().toBuffer();
    photoApi(() => strip);

    const meta = await image(await get("?w=360"));

    expect([meta.width, meta.height]).toEqual([108, 1080]);
  });

  it("are the original when it cannot be read as an image", async () => {
    photoApi(() => Buffer.from("not an image"));

    const response = await get("?w=360", { Accept: chrome });

    expect(response.status).toBe(200);
    expect(response.headers.get("Content-Type")).toBe("image/jpeg");
    expect(await response.text()).toBe("not an image");
  });
});

describe("next.config", () => {
  const images = nextConfig.images as { loader: string; loaderFile: string; deviceSizes: number[]; imageSizes: number[] };

  // Rewrites and redirects are fixed when the image is built, and the container build has no
  // DIYARAK_API_URL: a rewrite to the API sent every listing photo to localhost in production.
  it("has no rewrites, which would freeze the build machine's API address", () => {
    expect(nextConfig.rewrites).toBeUndefined();
  });

  // Next's own optimizer keeps a resized photo for a year without asking whether it is still public.
  it("sends next/image to the photo route, which offers every width it may ask for", () => {
    expect(images.loader).toBe("custom");
    expect(existsSync(join(portal, images.loaderFile))).toBe(true);
    expect([...images.imageSizes, ...images.deviceSizes]).toEqual([...publicPhotoWidths]);
    expect(photoLoader({ src: "/media/listings/a/photos/b", width: 640 })).toBe("/media/listings/a/photos/b?w=640");
    // The route has one quality for each size, so a quality on an image would do nothing.
    for (const component of ["Gallery.tsx", "ListingCard.tsx"])
      expect(readFileSync(join(portal, "components", component), "utf8")).not.toMatch(/quality=/);
  });

  it("lets a phone use one copy of a photo on a card, in the gallery and on the full screen", () => {
    const [card, gallery, fullScreen] = [cardPhotoSizes, galleryPhotoSizes, fullScreenPhotoSizes].map((sizes) => sizes.match(/^\(max-width: (?:640|900)px\) ([^,]+),/)?.[1]);
    expect(card).toBe("calc(100vw - 34px)");
    expect([gallery, fullScreen]).toEqual([card, card]);
  });
});
