import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("@/lib/managementApi", () => ({ apiBaseUrl: () => "http://api.test" }));

const { GET } = await import("@/app/media/listings/[listingId]/photos/[photoId]/route");
// @ts-expect-error -- next.config.mjs is plain JavaScript without type declarations.
const nextConfig = (await import("../next.config.mjs")).default as Record<string, unknown>;

const listingId = "042ecc0e-8025-4104-948b-3d89c06756ed";
const photoId = "6a6f6b7d-c88c-4ddb-af4d-baf524f151e0";
const fetchMock = vi.fn<typeof fetch>();

function get(ids: { listingId: string; photoId: string } = { listingId, photoId }, headers?: HeadersInit): Promise<Response> {
  return GET(new Request(`http://portal.test/media/listings/${ids.listingId}/photos/${ids.photoId}`, { headers }), {
    params: Promise.resolve(ids),
  });
}

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("listing photo route", () => {
  it("streams the photo from the API address it reads at run time, cacheable forever", async () => {
    fetchMock.mockResolvedValue(
      new Response(new Uint8Array([0xff, 0xd8, 0xff]), {
        headers: { "Content-Type": "image/jpeg", "Content-Length": "3", ETag: '"6a6f"' },
      }),
    );

    const response = await get();

    expect(fetchMock).toHaveBeenCalledOnce();
    expect(fetchMock.mock.calls[0]?.[0]).toBe(`http://api.test/api/market/public/listings/${listingId}/photos/${photoId}`);
    expect(response.status).toBe(200);
    expect(new Uint8Array(await response.arrayBuffer())).toEqual(new Uint8Array([0xff, 0xd8, 0xff]));
    expect(response.headers.get("Content-Type")).toBe("image/jpeg");
    expect(response.headers.get("Content-Length")).toBe("3");
    expect(response.headers.get("ETag")).toBe('"6a6f"');
    expect(response.headers.get("Cache-Control")).toBe("public, max-age=31536000, immutable");
    expect(response.headers.get("Cross-Origin-Resource-Policy")).toBe("same-origin");
  });

  it("passes revalidation through, so a cached photo is not downloaded again", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 304, headers: { ETag: '"6a6f"' } }));

    const response = await get(undefined, { "If-None-Match": '"6a6f"' });

    const sent = fetchMock.mock.calls[0]?.[1]?.headers as Record<string, string>;
    expect(sent["If-None-Match"]).toBe('"6a6f"');
    expect(response.status).toBe(304);
    expect(response.headers.get("ETag")).toBe('"6a6f"');
  });

  it.each([
    ["a listing id", { listingId: "../../account", photoId }],
    ["a photo id", { listingId, photoId: "x" }],
  ])("answers 404 for an invalid %s without calling the API", async (_, ids) => {
    const response = await get(ids);

    expect(response.status).toBe(404);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    ["missing", new Response('{"code":"market.listing_photo.not_found"}', { status: 404, headers: { "Content-Type": "application/problem+json" } }), 404],
    ["not an image", new Response("<html>", { status: 200, headers: { "Content-Type": "text/html" } }), 404],
    ["failing", new Response(null, { status: 500 }), 503],
  ])("does not cache a photo the API reports as %s", async (_, upstream, status) => {
    fetchMock.mockResolvedValue(upstream);

    const response = await get();

    expect(response.status).toBe(status);
    expect(response.headers.get("Cache-Control")).toBe("no-store");
    expect(await response.text()).toBe("");
  });

  it("answers 503 without caching when the API cannot be reached", async () => {
    fetchMock.mockRejectedValue(new TypeError("fetch failed"));

    const response = await get();

    expect(response.status).toBe(503);
    expect(response.headers.get("Cache-Control")).toBe("no-store");
    expect(response.headers.get("Retry-After")).toBe("5");
  });
});

describe("next.config", () => {
  // Rewrites and redirects are fixed when the image is built, and the container build has no
  // DIYARAK_API_URL: a rewrite to the API sent every listing photo to localhost in production.
  it("has no rewrites, which would freeze the build machine's API address", () => {
    expect(nextConfig.rewrites).toBeUndefined();
  });

  it("still lets next/image optimize listing photos", () => {
    const images = nextConfig.images as { localPatterns: Array<{ pathname: string }> };
    expect(images.localPatterns).toContainEqual({ pathname: "/media/listings/**" });
  });
});
