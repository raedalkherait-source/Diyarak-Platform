import { describe, expect, it, vi } from "vitest";

const contractorPages = vi.hoisted(() => [
  { items: [{ id: "11111111-1111-1111-1111-111111111111", specialty: "Tiling", governorate: "Homs" }], hasMore: true },
  { items: [{ id: "22222222-2222-2222-2222-222222222222", specialty: "Tiling", governorate: "Hama" }], hasMore: false },
]);

vi.mock("server-only", () => ({}));

vi.mock("@/lib/api", async () => ({
  ...(await vi.importActual<typeof import("@/lib/resilience")>("@/lib/resilience")),
  getPriceReport: vi.fn(async () => null),
  searchListings: vi.fn(async () => null),
  listOffPlanProjects: vi.fn(async () => null),
  listAgencies: vi.fn(async () => null),
  listContractors: vi.fn(async (page: number) => contractorPages[page - 1] ?? null),
}));

describe("sitemap", () => {
  it("lists every published contractor page across directory pages", async () => {
    const { default: sitemap } = await import("@/app/sitemap");
    const urls = (await sitemap()).map((entry) => entry.url);
    const paths = urls.map((url) => new URL(url).pathname);
    expect(urls.filter((url) => url.includes("/contractors?")).map((url) => url.split("?")[1])).toEqual([
      "specialty=Tiling", "governorate=Homs", "specialty=Tiling&amp;governorate=Homs", "governorate=Hama", "specialty=Tiling&amp;governorate=Hama",
    ]);
    expect(paths).toContain("/contractors/11111111-1111-1111-1111-111111111111");
    expect(paths).toContain("/contractors/22222222-2222-2222-2222-222222222222");
  });
});
