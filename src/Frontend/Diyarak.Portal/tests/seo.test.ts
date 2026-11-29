import { describe, expect, it } from "vitest";
import { isIndexableSearch } from "@/lib/seo";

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
