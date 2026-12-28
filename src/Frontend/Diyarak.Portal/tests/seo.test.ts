import { describe, expect, it, beforeEach, afterEach } from "vitest";
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { publicPhotoWidths } from "@/lib/photoPreview";
import { isIndexableSearch, listingStructuredData, textStart, breadcrumbStructuredData, linkPreviewPhoto, websiteStructuredData, organizationStructuredData, faqStructuredData } from "@/lib/seo";
import type { PublicListing } from "@/lib/types";

describe("the offer of a listing", () => {
  const offers = (rentPeriod: string | null) => data(rentPeriod).offers;
  const data = (rentPeriod: string | null) => listingStructuredData({
    listingId: "l", publishedAt: "2026-11-03T09:00:00+00:00", headline: "شقة", photos: [], property: { location: { city: "حلب" } },
    price: { isOnRequest: false, amount: 1200, currency: "USD", rentPeriod },
  } as unknown as PublicListing);

  it("comes with the day it was posted (ADR-0225)", () => {
    expect(data(null)).toMatchObject({ datePosted: "2026-11-03T09:00:00+00:00" });
  });

  it("does not pass a rent off as the price of the property (ADR-0224)", () => {
    expect(offers(null)).toMatchObject({ price: 1200, priceCurrency: "USD" });
    expect(offers("Year")).toMatchObject({ priceSpecification: { price: 1200, priceCurrency: "USD", unitCode: "ANN" } });
    expect(offers("Year")).not.toHaveProperty("price");
  });
});

describe("isIndexableSearch", () => {
  it("allows simple governorate filter", () => {
    expect(isIndexableSearch({ governorate: "Damascus" })).toBe(true);
  });

  it("allows transaction intent + category", () => {
    expect(isIndexableSearch({ transactionIntent: "Sell", propertyCategory: "Apartment" })).toBe(true);
  });

  it("allows page 1", () => {
    expect(isIndexableSearch({ governorate: "Damascus", page: "1" })).toBe(true);
  });

  it("rejects page > 1", () => {
    expect(isIndexableSearch({ governorate: "Damascus", page: "2" })).toBe(false);
  });

  it("rejects non-indexable key (priceMin)", () => {
    expect(isIndexableSearch({ governorate: "Damascus", priceMin: "100" })).toBe(false);
  });

  it("rejects array values", () => {
    expect(isIndexableSearch({ governorate: ["Damascus", "Aleppo"] })).toBe(false);
  });

  it("allows empty params", () => {
    expect(isIndexableSearch({})).toBe(true);
  });

  it("ignores undefined values", () => {
    expect(isIndexableSearch({ governorate: "Damascus", city: undefined })).toBe(true);
  });

  it("ignores empty string values", () => {
    expect(isIndexableSearch({ governorate: "Damascus", district: "" })).toBe(true);
  });
});

describe("structured data", () => {
  const original = process.env.PORTAL_PUBLIC_URL;

  beforeEach(() => { process.env.PORTAL_PUBLIC_URL = "https://diyarak.app"; });
  afterEach(() => {
    if (original !== undefined) process.env.PORTAL_PUBLIC_URL = original;
    else delete process.env.PORTAL_PUBLIC_URL;
  });

  it("breadcrumbStructuredData builds BreadcrumbList", () => {
    const result = breadcrumbStructuredData([
      { name: "الرئيسية", href: "/" },
      { name: "بحث" },
    ]);
    expect(result["@type"]).toBe("BreadcrumbList");
    const items = result.itemListElement as Array<Record<string, unknown>>;
    expect(items).toHaveLength(2);
    expect(items[0]!.position).toBe(1);
    expect(items[0]!.item).toBe("https://diyarak.app/");
    expect(items[1]!.position).toBe(2);
    expect(items[1]!).not.toHaveProperty("item");
  });

  it("websiteStructuredData includes SearchAction", () => {
    const result = websiteStructuredData();
    expect(result["@type"]).toBe("WebSite");
    expect(result.name).toBe("ديارك");
    expect(result.url).toBe("https://diyarak.app");
    const action = result.potentialAction as Record<string, unknown>;
    expect(action["@type"]).toBe("SearchAction");
  });

  it("organizationStructuredData includes logo and area", () => {
    const result = organizationStructuredData();
    expect(result["@type"]).toBe("Organization");
    expect(result.logo).toBe("https://diyarak.app/icon-192.png");
    const area = result.areaServed as Record<string, unknown>;
    expect(area.name).toBe("سوريا");
  });

  it("faqStructuredData builds FAQPage", () => {
    const result = faqStructuredData([{ question: "ما هو ديارك؟", answer: "منصة عقارات." }]);
    expect(result["@type"]).toBe("FAQPage");
    const entities = result.mainEntity as Array<Record<string, unknown>>;
    expect(entities).toHaveLength(1);
    expect(entities[0]!["@type"]).toBe("Question");
  });
});

describe("previews of shared listings", () => {
  // WhatsApp may show no preview when the photo has 600 KB or more, and an upload can have 10 MB.
  it("offer a resized cover photo, in a width the photo route has", () => {
    const listing = { listingId: "a", photos: [{ photoId: "b" }, { photoId: "c" }] } as PublicListing;
    expect(linkPreviewPhoto(listing)).toBe("/media/listings/a/photos/b?w=1080");
    expect(publicPhotoWidths).toContain(1080);
    expect(linkPreviewPhoto({ ...listing, photos: [] })).toBeNull();
  });

  it("end the publisher's words between two of them", () => {
    expect(textStart("مع مصعد.\n\nقريبة من السوق.", 40)).toBe("مع مصعد. قريبة من السوق.");
    expect(textStart("مع مصعد وشرفة", 10)).toBe("مع مصعد…");
    expect(textStart("شقة😀😀", 4)).toBe("شقة…");
  });

  it("are used by the listing page", () => {
    const page = readFileSync(join(__dirname, "..", "app", "listings", "[id]", "page.tsx"), "utf8");
    expect(page).toContain("const preview = linkPreviewPhoto(listing);");
    expect(page).not.toContain("photoSrc(");
  });
});

describe("entity page metadata", () => {
  it("builds canonical, Open Graph and Twitter tags", async () => {
    const { entityPageMetadata } = await import("@/lib/seo");
    const metadata = entityPageMetadata({ title: "مكتب الشام", description: "عقارات", path: "/agencies/abc", type: "profile" });
    expect(metadata.alternates).toEqual({ canonical: "/agencies/abc" });
    expect(metadata.openGraph).toMatchObject({
      title: "مكتب الشام",
      description: "عقارات",
      url: expect.stringMatching(/\/agencies\/abc$/),
      siteName: "ديارك",
      locale: "ar_SY",
      type: "profile",
    });
    expect(metadata.twitter).toEqual({ card: "summary", title: "مكتب الشام", description: "عقارات" });
    expect(metadata.robots).toBeUndefined();
  });

  it("marks non-indexable entities noindex but followable", async () => {
    const { entityPageMetadata } = await import("@/lib/seo");
    expect(entityPageMetadata({ title: "t", description: "d", path: "/p", indexable: false }).robots).toEqual({ index: false, follow: true });
  });

  it("never indexes the service unavailable state", async () => {
    const { serviceUnavailableMetadata } = await import("@/lib/seo");
    expect(serviceUnavailableMetadata.robots).toEqual({ index: false, follow: false });
    expect(serviceUnavailableMetadata.description).toBeUndefined();
  });
});
