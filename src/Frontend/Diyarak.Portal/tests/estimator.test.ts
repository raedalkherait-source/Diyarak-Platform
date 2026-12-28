import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import type { PriceReportEntry } from "@/lib/api";
import { estimate, estimatorHref, estimatorStart, parseArea } from "@/lib/estimator";

function entry(overrides: Partial<PriceReportEntry>): PriceReportEntry {
  return {
    area: "Damascus",
    transactionIntent: "Sell",
    propertyCategory: "Apartment",
    listingCount: 10,
    averagePrice: 120_000,
    medianPrice: 110_000,
    minPrice: 50_000,
    maxPrice: 300_000,
    currency: "USD",
    averagePricePerSquareMeter: 1500,
    medianPricePerSquareMeter: 1166.67,
    areaListingCount: 8,
    ...overrides,
  };
}

describe("parseArea", () => {
  it.each([
    ["100", 100],
    [" 85.5 ", 85.5],
    ["١٢٠", 120],
    ["٨٥٫٥", 85.5],
    ["1,250", 1250],
    ["100000", 100_000],
  ])("reads %j as %d square metres", (input, expected) => {
    expect(parseArea(input)).toBe(expected);
  });

  it.each(["", "0", "0.5", "abc", "100m", "-5", "100001"])("rejects %j", (input) => {
    expect(parseArea(input)).toBeNull();
  });
});

describe("the estimator for a listing (ADR-0234)", () => {
  it("starts with the property of the listing", () => {
    const href = estimatorHref("Aleppo", "Plot", { value: 2.5, unit: "Dunum" })!;
    const start = estimatorStart(Object.fromEntries(new URL(href, "https://x").searchParams));
    expect(start).toEqual({ governorate: "Aleppo", category: "Plot", area: "2.5", unit: "Dunum" });
    expect(parseArea(start.area, start.unit)).toBe(2500);
    expect(estimatorHref("Homs", "House", null)).toBe("/tools/estimator?governorate=Homs&category=House");
    expect(estimatorHref("Homs", "House", { value: 2, unit: "Hectare" })).toBe("/tools/estimator?governorate=Homs&category=House");
    // The price report has no garages.
    expect(estimatorHref("Homs", "GarageOrParkingSpace", { value: 20, unit: "SquareMeter" })).toBeNull();
  });

  it("starts as usual with an address that it does not understand", () => {
    const usual = { governorate: "Damascus", category: "Apartment", area: "100", unit: "SquareMeter" };
    expect(estimatorStart({})).toEqual(usual);
    expect(estimatorStart({ governorate: "constructor", category: "Castle", area: "abc", unit: "Dunum" })).toEqual(usual);
    expect(parseArea("10001", "Dunum")).toBeNull();
  });
});

describe("estimate", () => {
  it("multiplies the median price per square metre by the area, not the average or a total price", () => {
    expect(estimate([entry({})], "Damascus", "Apartment", "Sell", 100)).toEqual({
      currency: "USD",
      perSquareMeter: 1166.67,
      total: 116_667,
      listings: 8,
    });
  });

  it("uses US dollars when listings in them exist, and never mixes currencies", () => {
    const entries = [
      entry({ currency: "SYP", medianPricePerSquareMeter: 15_000_000, areaListingCount: 40 }),
      entry({ currency: "USD", medianPricePerSquareMeter: 1000, areaListingCount: 3 }),
    ];
    expect(estimate(entries, "Damascus", "Apartment", "Sell", 50)).toMatchObject({ currency: "USD", total: 50_000 });
  });

  it("falls back to the currency with the most listings that state an area", () => {
    const entries = [
      entry({ currency: "EUR", medianPricePerSquareMeter: 900, areaListingCount: 3 }),
      entry({ currency: "SYP", medianPricePerSquareMeter: 12_000_000, areaListingCount: 9 }),
    ];
    expect(estimate(entries, "Damascus", "Apartment", "Sell", 10)).toMatchObject({ currency: "SYP", total: 120_000_000 });
  });

  it("estimates rent from rent listings only", () => {
    const entries = [entry({}), entry({ transactionIntent: "Rent", medianPricePerSquareMeter: 4.5, areaListingCount: 5 })];
    expect(estimate(entries, "Damascus", "Apartment", "Rent", 120)).toMatchObject({ total: 540, listings: 5 });
  });

  it("gives no estimate without a price per square metre, a matching row or a valid area", () => {
    expect(estimate([entry({ medianPricePerSquareMeter: null })], "Damascus", "Apartment", "Sell", 100)).toBeNull();
    expect(estimate([entry({})], "Aleppo", "Apartment", "Sell", 100)).toBeNull();
    expect(estimate([entry({})], "Damascus", "House", "Sell", 100)).toBeNull();
    expect(estimate([entry({})], "Damascus", "Apartment", "Sell", null)).toBeNull();
  });
});

describe("estimator page", () => {
  it("loads the report on the server instead of fetching a portal route that does not exist", () => {
    const page = readFileSync(join(__dirname, "..", "app", "tools", "estimator", "page.tsx"), "utf8");
    expect(page).not.toMatch(/^"use client"/);
    expect(page).toContain("getPriceReport()");
    expect(page).not.toContain("fetch(");
  });
});
