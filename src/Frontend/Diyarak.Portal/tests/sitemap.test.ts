import { describe, expect, it, vi } from "vitest";

const agency = (agencyId: string, verified: boolean) => ({ agencyId, name: "مكتب", verified });

const listingPages = vi.hoisted(() => [] as Array<{ items: unknown[]; hasMore: boolean }>);

const agencyPages = vi.hoisted(() => [] as Array<{ items: unknown[]; hasMore: boolean }>);

vi.mock("@/lib/api", () => ({
  searchListings: vi.fn(async (query: URLSearchParams) => listingPages[Number(query.get("page")) - 1] ?? null),
  listOffPlanProjects: vi.fn(async () => null),
  listAgencies: vi.fn(async (page: number) => agencyPages[page - 1] ?? null),
  listContractors: vi.fn(async () => null),
}));

describe("sitemap", () => {
  it("lists published listings, and verified agencies from the directory", async () => {
    listingPages.push(
      { items: [{ listingId: "a1" }, { listingId: "a2" }], hasMore: true },
      { items: [{ listingId: "a3" }], hasMore: false },
    );
    agencyPages.push(
      { items: [agency("1", true), agency("2", true)], hasMore: true },
      { items: [agency("3", true), agency("4", false)], hasMore: true },
      { items: [agency("5", false)], hasMore: false },
    );

    const { default: sitemap } = await import("@/app/sitemap");
    const paths = (await sitemap()).map((entry) => new URL(entry.url).pathname);

    expect(paths.filter((path) => path.startsWith("/listings/"))).toEqual(["/listings/a1", "/listings/a2", "/listings/a3"]);
    expect(paths.filter((path) => path.startsWith("/agencies"))).toEqual(["/agencies", "/agencies/1", "/agencies/2", "/agencies/3"]);
  });
});
