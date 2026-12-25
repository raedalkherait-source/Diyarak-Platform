import { createElement, type ReactNode } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { closureShownUntil, endedListingTitles, endedProperty, similarListingsHref } from "@/lib/endedListing";
import type { PublicListingClosure } from "@/lib/types";

vi.mock("server-only", () => ({}));
vi.mock("next/headers", () => ({ headers: async () => new Headers() }));
vi.mock("next/cache", () => ({ revalidateTag: vi.fn() }));
vi.mock("next/navigation", async (original) => ({ ...(await original<object>()), useRouter: () => ({ refresh: vi.fn() }) }));
// An async server component, which a static render cannot wait for.
vi.mock("@/components/RelatedListings", () => ({
  RelatedListings: (props: object) => createElement("div", { "data-related": JSON.stringify(props) }),
}));
vi.stubEnv("DIYARAK_API_URL", "http://api.test");

const { default: ListingLayout } = await import("@/app/listings/[id]/layout");
const { default: ListingPage, generateMetadata } = await import("@/app/listings/[id]/page");
const { serviceUnavailableMetadata } = await import("@/lib/seo");
const { refreshPublicPages } = await import("@/lib/publicCache");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const params = Promise.resolve({ id });
const listingUrl = `http://api.test/api/market/public/listings/${id}`;
const closure: PublicListingClosure = {
  listingId: id, reason: "Sold", transactionIntent: "Sell", propertyCategory: "Apartment", commercialSubtype: null, governorate: "Damascus",
};

/** What the API answers for the listing itself and for its closure. */
function answer(listing: number, ended: PublicListingClosure | number): string[] {
  const asked: string[] = [];
  vi.stubGlobal("fetch", async (url: string) => {
    asked.push(url);
    if (url === listingUrl) return new Response(null, { status: listing });
    expect(url).toBe(`${listingUrl}/closure`);
    return typeof ended === "number" ? new Response(null, { status: ended }) : Response.json(ended);
  });
  return asked;
}

const layout = () => ListingLayout({ children: "page", params }) as Promise<ReactNode>;
const page = async () => renderToStaticMarkup(await ListingPage({ params }));
const notFound = { digest: "NEXT_HTTP_ERROR_FALLBACK;404" };

beforeEach(() => {
  refreshPublicPages();
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("the page of a listing that is no longer published (ADR-0113)", () => {
  it("says that it was sold and offers similar listings", async () => {
    answer(404, closure);

    expect(await layout()).toBe("page");
    const html = await page();
    expect(html).toContain("<h1>تم بيع هذا العقار</h1>");
    expect(html).toContain("شقة في دمشق");
    expect(html).toContain('href="/search?transactionIntent=Sell&amp;propertyCategory=Apartment&amp;governorate=Damascus"');
    expect(html).toContain("data-related");
    expect(html).not.toContain("إظهار الرقم");
  });

  it("says that it was rented", async () => {
    answer(404, { ...closure, reason: "Rented", transactionIntent: "Rent" });

    expect(await page()).toContain("<h1>تم تأجير هذا العقار</h1>");
  });

  it("stays out of search engines", async () => {
    answer(404, closure);

    expect(await generateMetadata({ params })).toEqual({
      title: "تم بيع هذا العقار",
      description: "شقة في دمشق. شاهد عقارات مشابهة ما زالت متاحة على ديارك.",
      robots: { index: false },
    });
  });

  it("is a real 404 when nothing may be said about it", async () => {
    answer(404, 404);

    await expect(layout()).rejects.toMatchObject(notFound);
    await expect(page()).rejects.toMatchObject(notFound);
    await expect(generateMetadata({ params })).rejects.toMatchObject(notFound);
  });

  it("is not a 404 while the API cannot say", async () => {
    answer(404, 500);

    expect(await layout()).toBe("page");
    expect(await page()).toContain("الخدمة غير متاحة مؤقتاً");
    expect(await generateMetadata({ params })).toBe(serviceUnavailableMetadata);
  });

  it("asks about the closure only when the listing is not published", async () => {
    const asked = answer(500, closure);

    expect(await layout()).toBe("page");
    expect(await page()).toContain("الخدمة غير متاحة مؤقتاً");
    expect(new Set(asked)).toEqual(new Set([listingUrl]));
  });
});

describe("ended listing texts", () => {
  it("names both ways a listing ends", () => {
    expect(endedListingTitles).toEqual({ Sold: "تم بيع هذا العقار", Rented: "تم تأجير هذا العقار" });
  });

  it("names the kind of property and its governorate, as far as they are known", () => {
    expect(endedProperty(closure)).toBe("شقة في دمشق");
    expect(endedProperty({ ...closure, propertyCategory: "CommercialProperty", commercialSubtype: "Retail" })).toBe("محل تجاري في دمشق");
    expect(endedProperty({ ...closure, governorate: null })).toBe("شقة");
    expect(similarListingsHref({ ...closure, governorate: null })).toBe("/search?transactionIntent=Sell&propertyCategory=Apartment");
  });

  it("tells the owner until when visitors see it", () => {
    const now = new Date("2026-12-25T09:00:00Z");
    expect(closureShownUntil({ closurePublicUntil: "2026-12-25T09:00:01+00:00" }, now)).toBe("2026-12-25T09:00:01+00:00");
    expect(closureShownUntil({ closurePublicUntil: "2026-12-25T09:00:00+00:00" }, now)).toBeNull();
    expect(closureShownUntil({ closurePublicUntil: null }, now)).toBeNull();
  });
});
