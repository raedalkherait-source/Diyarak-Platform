import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { pageHref, priceOrderNote, sortOptions, toApiQuery } from "@/lib/search";

describe("the order chosen on the search page (ADR-0211)", () => {
  it("offers only what the API knows", () => {
    const api = readFileSync(join(__dirname, "..", "..", "..", "Hosts", "Diyarak.Api", "Market", "PublicMarketListingEndpointRouteBuilderExtensions.cs"), "utf8");
    const known = [...api.matchAll(/\["(\w+)"\] = PublishedListingOrder\./g)].map(([, value]) => value);
    expect(known).toEqual(Object.keys(sortOptions));
  });

  it("goes with the search from page to page, and leaves out what is not an order", () => {
    expect(pageHref({ sort: "price_asc" }, 2)).toContain("sort=price_asc");
    for (const sort of ["cheapest", "toString", ""]) expect(toApiQuery({ sort }).has("sort")).toBe(false);
  });

  it("says how prices in two currencies are ordered, only when both can appear", () => {
    expect(priceOrderNote({ sort: "price_asc" })).toContain("بالدولار أولاً");
    expect(priceOrderNote({ sort: "price_desc", governorate: "Homs" })).toContain("بالدولار أولاً");
    expect(priceOrderNote({ sort: "price_asc", priceMax: "50000" })).toBeNull();
    expect(priceOrderNote({ sort: "area_desc" })).toBeNull();
    expect(priceOrderNote({ sort: "meter_price_asc" })).toContain("بالدولار أولاً");
    expect(priceOrderNote({ sort: "meter_price_asc", priceMax: "50000" })).toBe("في الآخر الإعلانات التي لم يُذكر سعرها أو مساحتها.");
    expect(priceOrderNote({})).toBeNull();
  });
});
