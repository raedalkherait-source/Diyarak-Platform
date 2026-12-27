import { describe, expect, it, vi } from "vitest";

const listing = (listingId: string, transactionIntent = "Sell", governorate: string | null = "Aleppo") =>
  ({ listingId, context: { transactionIntent }, property: { category: "Apartment", location: { governorate } } });
const agency = (agencyId: string, verified: boolean) => ({ agencyId, name: "مكتب", verified });

const listingPages = vi.hoisted(() => [] as Array<{ items: unknown[]; hasMore: boolean }>);

const agencyPages = vi.hoisted(() => [] as Array<{ items: unknown[]; hasMore: boolean }>);

vi.mock("server-only", () => ({}));

vi.mock("@/lib/api", async () => ({
  ...(await vi.importActual<typeof import("@/lib/resilience")>("@/lib/resilience")),
  getPriceReport: vi.fn(async (governorate?: string) => ({
    entries: governorate === "Hama" ? [] : [{ area: "Homs" }, { area: "Homs" }, { area: "Hama" }],
  })),
  searchListings: vi.fn(async (query: URLSearchParams) => listingPages[Number(query.get("page")) - 1] ?? null),
  listOffPlanProjects: vi.fn(async () => null),
  listAgencies: vi.fn(async (page: number) => agencyPages[page - 1] ?? null),
  listContractors: vi.fn(async () => null),
}));

describe("sitemap", () => {
  it("lists published listings, and verified agencies from the directory", async () => {
    listingPages.push(
      { items: [listing("a1"), listing("a2")], hasMore: true },
      { items: [listing("a3", "Rent", null)], hasMore: false },
    );
    agencyPages.push(
      { items: [agency("1", true), agency("2", true)], hasMore: true },
      { items: [agency("3", true), agency("4", false)], hasMore: true },
      { items: [agency("5", false)], hasMore: false },
    );

    const { default: sitemap } = await import("@/app/sitemap");
    const urls = (await sitemap()).map((entry) => entry.url);
    const paths = urls.map((url) => new URL(url).pathname);

    // One bare "&" makes the whole file unreadable, and pages without a listing are not named (ADR-0217).
    expect(urls.filter((url) => /&(?!amp;)/.test(url))).toEqual([]);
    expect(urls.filter((url) => url.includes("/search?")).map((url) => url.split("?")[1]!.replaceAll("&amp;", "&")).sort()).toEqual([
      "governorate=Aleppo",
      "propertyCategory=Apartment",
      "propertyCategory=Apartment&governorate=Aleppo",
      "transactionIntent=Rent",
      "transactionIntent=Rent&propertyCategory=Apartment",
      "transactionIntent=Sell",
      "transactionIntent=Sell&governorate=Aleppo",
      "transactionIntent=Sell&propertyCategory=Apartment",
      "transactionIntent=Sell&propertyCategory=Apartment&governorate=Aleppo",
    ]);
    expect(urls.filter((url) => url.includes("/prices?")).map((url) => url.split("?")[1])).toEqual(["governorate=Homs"]);

    expect(paths.filter((path) => path.startsWith("/listings/"))).toEqual(["/listings/a1", "/listings/a2", "/listings/a3"]);
    expect(paths.filter((path) => path.startsWith("/agencies"))).toEqual(["/agencies", "/agencies/1", "/agencies/2", "/agencies/3"]);
  });
});
