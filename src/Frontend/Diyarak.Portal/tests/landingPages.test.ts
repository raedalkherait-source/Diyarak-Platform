import { beforeEach, describe, expect, it, vi } from "vitest";
import type { Metadata } from "next";

const api = vi.hoisted(() => ({ searchListings: vi.fn(), getPriceReport: vi.fn(), listOffPlanProjects: vi.fn(), listContractors: vi.fn() }));
vi.mock("server-only", () => ({}));
vi.mock("@/lib/api", async () => ({ ...(await vi.importActual<typeof import("@/lib/resilience")>("@/lib/resilience")), ...api }));

type Page = { generateMetadata: (props: { searchParams: Promise<Record<string, string>> }) => Promise<Metadata> };
const pages: Record<string, () => Promise<unknown>> = {
  "/search": () => import("@/app/search/page"),
  "/prices": () => import("@/app/prices/page"),
  "/projects": () => import("@/app/projects/(index)/page"),
  "/contractors": () => import("@/app/contractors/(index)/page"),
};
const of = async (address: string) => {
  const { pathname, searchParams } = new URL(address, "https://diyarak.app");
  return ((await pages[pathname]!()) as Page).generateMetadata({ searchParams: Promise.resolve(Object.fromEntries(searchParams)) });
};
const answer = (count: number) => {
  for (const call of Object.values(api)) call.mockResolvedValue({ items: Array(count).fill({}), entries: Array(count).fill({}), hasMore: false });
};

/** What search engines are told about pages that list something (ADR-0217). */
describe("landing pages", () => {
  beforeEach(() => answer(1));

  it.each([
    ["/search", "/search", "عقارات في سوريا"],
    ["/search?governorate=Aleppo&transactionIntent=Sell&propertyCategory=Apartment", "/search?transactionIntent=Sell&propertyCategory=Apartment&governorate=Aleppo", "شقق للبيع في حلب"],
    ["/search?governorate=Homs&district=&page=1", "/search?governorate=Homs", "عقارات في حمص"],
    ["/prices", "/prices", "أسعار العقارات في سوريا"],
    ["/prices?governorate=Aleppo", "/prices?governorate=Aleppo", "أسعار العقارات في حلب"],
    ["/projects", "/projects", "مشاريع على المخطط"],
    ["/projects?governorate=Aleppo", "/projects?governorate=Aleppo", "مشاريع على المخطط في حلب"],
    ["/contractors?governorate=Aleppo&specialty=Painting", "/contractors?specialty=Painting&governorate=Aleppo", "مقاولون في حلب — دهان"],
  ])("%s names itself as %s", async (address, canonical, title) => {
    const metadata = await of(address);
    expect(metadata).toMatchObject({ title, alternates: { canonical } });
    expect(metadata.robots).toBeUndefined();
    // A failing API is no reason to be forgotten.
    for (const call of Object.values(api)) call.mockRejectedValue(new (await import("@/lib/resilience")).ApiUnavailableError("down"));
    expect((await of(address)).robots).toBeUndefined();
  });

  it.each([
    "/search?governorate=Narnia", "/search?governorate=Aleppo&page=2", "/search?district=x", "/search?governorate=Aleppo&sort=price_asc",
    "/prices?governorate=Narnia", "/projects?governorate=toString", "/projects?page=2", "/projects?agency=1", "/contractors?q=x", "/contractors?page=2",
  ])("%s is not indexed", async (address) => {
    const metadata = await of(address);
    expect(metadata.robots).toEqual({ index: false, follow: true });
    expect(metadata.alternates).toBeUndefined();
  });

  it.each(["/search?governorate=Aleppo", "/prices?governorate=Aleppo", "/projects?governorate=Aleppo", "/contractors?specialty=Painting"])(
    "%s is not indexed while it lists nothing", async (address) => {
      answer(0);
      expect((await of(address)).robots).toEqual({ index: false, follow: true });
    });
});
