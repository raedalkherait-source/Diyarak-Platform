import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { RawSearchParams } from "@/lib/search";

const api = vi.hoisted(() => ({ searchListings: vi.fn() }));
vi.mock("@/lib/api", () => ({ searchListings: api.searchListings }));

const { NoResults } = await import("@/components/NoResults");

const listing = (headline: string) => ({
  listingId: "042ecc0e-8025-4104-948b-3d89c06756ed",
  headline,
  context: { publishingRole: "Owner", transactionIntent: "Rent" },
  price: { isOnRequest: true, amount: null, currency: null },
  property: { category: "Apartment", livingArea: null, bedroomCount: null, floorNumber: null, location: { city: "دمشق", district: null, governorate: "Damascus" } },
  photos: [],
  featured: false,
});

/** The API holds listings for the searches that `finds` accepts. */
function apiWith(finds: (query: URLSearchParams) => boolean, hasMore = false) {
  api.searchListings.mockImplementation(async (query: URLSearchParams) => ({ items: finds(query) ? [listing("شقة قريبة")] : [], page: 1, pageSize: 12, hasMore }));
}

const render = async (params: RawSearchParams, page = 1) => renderToStaticMarkup(await NoResults({ params, page }));
const links = (html: string) =>
  [...html.matchAll(/<a[^>]*class="button secondary"[^>]*href="([^"]*)"[^>]*>(.*?)<\/a>/g)].map(([, href, text]) => [href!.replaceAll("&amp;", "&"), text]);

beforeEach(() => {
  api.searchListings.mockReset();
});

describe("a search without results", () => {
  it("names each condition that hides listings, and shows what is there without the least important", async () => {
    apiWith((query) => !query.has("bedroomCountMin") || !query.has("priceMax"));

    const html = await render({ governorate: "Damascus", transactionIntent: "Rent", bedroomCountMin: "5", priceMax: "50", sort: "price_asc" });

    expect(links(html)).toEqual([
      ["/search?transactionIntent=Rent&governorate=Damascus&priceMax=50&sort=price_asc&priceCurrency=USD", "بلا «غرف النوم: 5 على الأقل» (1)"],
      ["/search?transactionIntent=Rent&governorate=Damascus&bedroomCountMin=5&sort=price_asc", "بلا «السعر: حتى 50 $» (1)"],
    ]);
    expect(html).toContain("إعلانات بلا «غرف النوم: 5 على الأقل»");
    expect(html).toContain("شقة قريبة");
  });

  it("offers a simpler search when no single condition is to blame", async () => {
    apiWith((query) => !query.has("priceMax") && !query.has("district"), true);

    const html = await render({ governorate: "Homs", propertyCategory: "Apartment", district: "الوعر", priceMax: "50" });

    expect(links(html)).toEqual([["/search?propertyCategory=Apartment&governorate=Homs", "شقق في حمص (أكثر من 1)"]]);
  });

  it("goes back to all listings when nothing is near", async () => {
    apiWith(() => false);
    expect(links(await render({ governorate: "Homs", priceMax: "50" }))).toEqual([["/search", "كل الإعلانات"]]);
  });

  it("says that there are no listings when nothing was asked for", async () => {
    const html = await render({});
    expect(html).toContain("لا توجد إعلانات منشورة بعد");
    expect(html).toContain('href="/my/new"');
    expect(api.searchListings).not.toHaveBeenCalled();
  });

  it("leads back from a page past the last one", async () => {
    expect(links(await render({ governorate: "Homs", page: "99" }, 99))).toEqual([["/search?governorate=Homs&page=1", "إلى أول النتائج"]]);
    expect(api.searchListings).not.toHaveBeenCalled();
  });

  it("still answers when the searches fail", async () => {
    api.searchListings.mockRejectedValue(new Error("down"));
    expect(await render({ governorate: "Homs", priceMax: "50" })).toContain("لا توجد نتائج مطابقة");
  });

  it("asks the API at most 11 times, whatever was filled in", async () => {
    apiWith(() => false);
    await render({
      transactionIntent: "Rent", propertyCategory: "Apartment", governorate: "Homs", district: "الوعر", city: "حمص", bbox: "33,36,34,37", priceMin: "10", priceMax: "50",
      bedroomCountMin: "3", livingAreaMin: "50", livingAreaMax: "90", legalTitleType: "GreenDeed", finishingLevel: "Luxury", propertyFeature: ["Balcony", "Garden"],
    });
    expect(api.searchListings.mock.calls.length).toBeLessThanOrEqual(11);
  });
});
