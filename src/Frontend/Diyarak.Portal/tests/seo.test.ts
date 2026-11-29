import { describe, expect, it, beforeEach, afterEach } from "vitest";
import { isIndexableSearch, breadcrumbStructuredData, websiteStructuredData, organizationStructuredData, faqStructuredData } from "@/lib/seo";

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
