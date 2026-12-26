import { afterEach, describe, expect, it, vi } from "vitest";
import { loadCompared } from "@/lib/compare";

const items = ["a", "b", "c", "d"].map((id) => ({ id, headline: `إعلان ${id}` }));

afterEach(() => vi.unstubAllGlobals());

describe("the listings to compare", () => {
  it("keeps apart what is gone and what did not load (ADR-0145)", async () => {
    vi.stubGlobal("fetch", async (url: string) => {
      if (url.endsWith("/a")) return Response.json({ listingId: "a" });
      if (url.endsWith("/b")) return new Response("{}", { status: 404 });
      if (url.endsWith("/c")) return new Response("Bad gateway", { status: 502 });
      throw new TypeError("offline");
    });

    expect(await loadCompared(items)).toEqual({ listings: [{ listingId: "a" }], gone: ["إعلان b"], failed: 2 });
  });

  it("asks for nothing when nothing was chosen", async () => {
    expect(await loadCompared([])).toEqual({ listings: [], gone: [], failed: 0 });
  });
});
