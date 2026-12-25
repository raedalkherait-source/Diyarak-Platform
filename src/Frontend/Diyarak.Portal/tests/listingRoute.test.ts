import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const visitor = vi.hoisted(() => ({ headers: new Headers() }));
vi.mock("server-only", () => ({}));
vi.mock("next/headers", () => ({ headers: async () => visitor.headers }));
vi.mock("next/cache", () => ({ revalidateTag: vi.fn() }));
vi.stubEnv("DIYARAK_API_URL", "http://api.test");

const { GET } = await import("@/app/api/listings/[id]/route");
const { refreshPublicPages } = await import("@/lib/publicCache");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const fetchMock = vi.fn<typeof fetch>();

function get(listingId: string): Promise<Response> {
  return GET(new Request(`http://portal.test/api/listings/${listingId}`), { params: Promise.resolve({ id: listingId }) });
}

beforeEach(() => {
  refreshPublicPages();
  visitor.headers = new Headers();
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("listing route for the comparison page", () => {
  it("passes the published listing through, forwarding the visitor address", async () => {
    fetchMock.mockResolvedValue(Response.json({ listingId: id, headline: "شقة" }));

    visitor.headers = new Headers({ "X-Forwarded-For": "203.0.113.7" });
    const response = await get(id);

    expect(fetchMock.mock.calls[0]?.[0]).toBe(`http://api.test/api/market/public/listings/${id}`);
    expect((fetchMock.mock.calls[0]?.[1]?.headers as Record<string, string>)["X-Forwarded-For"]).toBe("203.0.113.7");
    expect(response.status).toBe(200);
    expect(await response.json()).toEqual({ listingId: id, headline: "شقة" });
    expect(response.headers.get("X-Robots-Tag")).toBe("noindex, nofollow");
    // The browser keeps no copy, so a listing that was sold leaves the comparison like the other pages.
    expect(response.headers.get("Cache-Control")).toBe("no-store");
  });

  it("answers 404 for an invalid id without calling the API", async () => {
    expect((await get("../../account")).status).toBe(404);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it.each([
    [404, 404],
    [400, 404],
    [429, 503],
    [500, 503],
  ])("maps an API %d to %d, uncached", async (apiStatus, status) => {
    fetchMock.mockResolvedValue(new Response(null, { status: apiStatus }));

    const response = await get(id);

    expect(response.status).toBe(status);
    expect(response.headers.get("Cache-Control")).toBe("no-store");
  });

  it("answers 503 when the API cannot be reached", async () => {
    fetchMock.mockRejectedValue(new TypeError("fetch failed"));

    expect((await get(id)).status).toBe(503);
  });
});
