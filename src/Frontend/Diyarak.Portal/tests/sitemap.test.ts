import { describe, expect, it, vi } from "vitest";

const agency = (agencyId: string, verified: boolean) => ({ agencyId, name: "مكتب", verified });

const listingPages = vi.hoisted(() => [] as Array<{ items: unknown[]; hasMore: boolean }>);

vi.mock("@/lib/api", () => ({
  searchListings: vi.fn(async (query: URLSearchParams) => listingPages[Number(query.get("page")) - 1] ?? null),
  listOffPlanProjects: vi.fn(async () => null),
  listContractors: vi.fn(async () => null),
}));

describe("sitemap agency pages", () => {
  it("lists each verified agency once, collected from the listing pages", async () => {
    listingPages.push(
      {
        items: [
          { listingId: "a1", agency: agency("11111111-1111-1111-1111-111111111111", true) },
          { listingId: "a2", agency: agency("22222222-2222-2222-2222-222222222222", false) },
          { listingId: "a3", agency: null },
        ],
        hasMore: true,
      },
      { items: [{ listingId: "a4", agency: agency("11111111-1111-1111-1111-111111111111", true) }], hasMore: false },
    );

    const { default: sitemap } = await import("@/app/sitemap");
    const paths = (await sitemap()).map((entry) => new URL(entry.url).pathname);

    expect(paths.filter((path) => path.startsWith("/listings/"))).toEqual(["/listings/a1", "/listings/a2", "/listings/a3", "/listings/a4"]);
    expect(paths.filter((path) => path.startsWith("/agencies/"))).toEqual(["/agencies/11111111-1111-1111-1111-111111111111"]);
  });
});
