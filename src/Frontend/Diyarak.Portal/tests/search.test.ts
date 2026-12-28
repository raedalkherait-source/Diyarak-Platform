import { describe, expect, it } from "vitest";
import { describeSearch } from "@/lib/widerSearch";
import { chosenPlace, firstValue, formatBbox, pageHref, parseBbox, savedSearchHref, savedSearchName, savedSearchQuery, searchWithArea, toApiQuery, type RawSearchParams, unreadNumbers } from "@/lib/search";

describe("toApiQuery", () => {
  it("forwards known search keys", () => {
    const query = toApiQuery({ governorate: "Damascus", propertyCategory: "Apartment" });
    expect(query.get("governorate")).toBe("Damascus");
    expect(query.get("propertyCategory")).toBe("Apartment");
  });

  it("drops unknown keys", () => {
    const query = toApiQuery({ evil: "value", governorate: "Damascus" });
    expect(query.has("evil")).toBe(false);
  });

  it("looks for words, also in a saved search and in its name", () => {
    const params = { q: " مصعد ", governorate: "Aleppo", propertyCategory: "Apartment", page: "2" };
    expect(toApiQuery(params).get("q")).toBe("مصعد");
    expect(new URLSearchParams(savedSearchQuery(params)).get("q")).toBe("مصعد");
    expect(describeSearch(params)).toBe("شقق في حلب، فيها «مصعد»");
    expect(describeSearch({ ...params, q: "ش".repeat(101) })).toBe("شقق في حلب");
  });

  it("looks for kinds of commercial property, but not among flats", () => {
    const params = { propertyCategory: "CommercialProperty", commercialSubtype: "Retail", governorate: "Aleppo", bathroomCountMin: "٢", constructionYearMin: "2010" };
    const query = toApiQuery(params);
    expect([query.get("commercialSubtype"), query.get("bathroomCountMin"), query.get("constructionYearMin")]).toEqual(["Retail", "2", "2010"]);
    expect(describeSearch(params)).toBe("محلات تجارية في حلب");
    const flats = { ...params, propertyCategory: "Apartment" };
    expect(toApiQuery(flats).has("commercialSubtype")).toBe(false);
    expect(describeSearch(flats)).toBe("شقق في حلب");
  });

  it("looks for floors and parking spaces, but not of land (ADR-0236)", () => {
    const params = { floorMin: "0", floorMax: "3", parkingSpaceCountMin: "١" };
    const found = (more: RawSearchParams) => {
      const query = toApiQuery({ ...params, ...more });
      return ["floorMin", "floorMax", "parkingSpaceCountMin"].map((key) => query.get(key));
    };
    expect(found({ propertyCategory: "Apartment" })).toEqual(["0", "3", "1"]);
    expect(found({ floorMin: "-1", floorMax: "" })).toEqual(["-1", null, "1"]);
    expect(found({ floorMin: "99", floorMax: "أول" })).toEqual([null, null, "1"]);
    expect(found({ propertyCategory: "Plot" })).toEqual([null, null, null]);
    expect(unreadNumbers({ parkingSpaceCountMin: "x" })).toEqual(["مواقف السيارات"]);
  });

  it("looks for what is free by a day (ADR-0237)", () => {
    const day = `${new Date().getUTCFullYear() + 1}-07-15`;
    expect(toApiQuery({ availableBy: day }).get("availableBy")).toBe(day);
    expect(new URLSearchParams(savedSearchQuery({ availableBy: day })).get("availableBy")).toBe(day);
    expect(new URLSearchParams(savedSearchQuery({ negotiable: "true" })).get("negotiable")).toBe("true");
    expect(toApiQuery({ negotiable: "false" }).has("negotiable")).toBe(false);
    for (const wrong of ["0002-07-15", "2026-02-30", "غداً", "9999-01-01"]) expect(toApiQuery({ availableBy: wrong }).has("availableBy")).toBe(false);
  });

  it("looks in Damascus and its countryside at once (ADR-0239)", () => {
    const params = { propertyCategory: "Apartment", governorate: "DamascusAndRif" };
    const both = ["Damascus", "RifDimashq"];
    expect(toApiQuery(params).getAll("governorate")).toEqual(both);
    expect(describeSearch(params)).toBe("شقق في دمشق وريفها");
    expect(chosenPlace(params)).toBe("DamascusAndRif");
    // A saved search holds both, in the API's own order.
    const saved = savedSearchQuery(params);
    expect(new URLSearchParams(saved).getAll("governorate")).toEqual(both);
    expect(savedSearchHref("governorate=RifDimashq&governorate=Damascus")).toBe("/search?governorate=DamascusAndRif");
    for (const href of [savedSearchHref(saved), pageHref(params, 2), searchWithArea(toApiQuery(params).toString(), null)])
      expect(new URL(href, "https://x").searchParams.getAll("governorate")).toEqual(["DamascusAndRif"]);
    expect(chosenPlace({ governorate: "Aleppo" })).toBe("Aleppo");
    expect(chosenPlace({})).toBe("");
    expect(describeSearch({ governorate: ["Homs", "Hama"] })).toBe("عقارات في حمص وحماة");
  });

  it("turns a range round that ends before it starts", () => {
    const query = toApiQuery({ priceMin: "90000", priceMax: "50000", livingAreaMin: "150", livingAreaMax: "90", floorMin: "10", floorMax: "2" });
    expect(["priceMin", "priceMax", "livingAreaMin", "livingAreaMax", "floorMin", "floorMax"].map((key) => query.get(key)))
      .toEqual(["50000", "90000", "90", "150", "2", "10"]);
  });

  it("names the features, and keeps the name of a saved search short enough", () => {
    const params = { governorate: "Aleppo", propertyFeature: ["Elevator", "SolarPowerSystem"], q: "حديقة" };
    expect(describeSearch(params)).toBe("عقارات في حلب، المزايا: مصعد، طاقة شمسية، فيها «حديقة»");
    expect(savedSearchName(describeSearch(params))).toBe(describeSearch(params));
    const long = savedSearchName(describeSearch({ ...params, q: "ش".repeat(100) }));
    expect(long).toHaveLength(80);
    expect(long.endsWith("…")).toBe(true);
  });

  it("sets default page and pageSize", () => {
    const query = toApiQuery({});
    expect(query.get("page")).toBe("1");
    expect(query.get("pageSize")).toBe("12");
  });

  it("accepts custom pageSize", () => {
    const query = toApiQuery({}, 24);
    expect(query.get("pageSize")).toBe("24");
  });

  it("rejects non-numeric price values", () => {
    const query = toApiQuery({ priceMin: "abc" });
    expect(query.has("priceMin")).toBe(false);
  });

  it("adds priceCurrency default when price bound exists", () => {
    const query = toApiQuery({ priceMin: "100" });
    expect(query.get("priceCurrency")).toBe("USD");
  });

  it("strips priceCurrency when no price bounds", () => {
    const query = toApiQuery({ priceCurrency: "SYP" });
    expect(query.has("priceCurrency")).toBe(false);
  });

  it("adds livingAreaUnit when area bound exists", () => {
    const query = toApiQuery({ livingAreaMin: "50" });
    expect(query.get("livingAreaUnit")).toBe("SquareMeter");
  });

  it("keeps dunums as the unit of the area, and nothing it does not know (ADR-0229)", () => {
    expect(toApiQuery({ livingAreaMin: "2.5", livingAreaUnit: "Dunum" }).get("livingAreaUnit")).toBe("Dunum");
    expect(toApiQuery({ livingAreaMin: "2.5", livingAreaUnit: "Acre" }).getAll("livingAreaUnit")).toEqual(["SquareMeter"]);
    expect(toApiQuery({ livingAreaUnit: "Dunum" }).has("livingAreaUnit")).toBe(false);
    const saved = savedSearchQuery({ livingAreaMax: "5", livingAreaUnit: "Dunum" });
    for (const href of [savedSearchHref(saved), searchWithArea(saved, null), pageHref({ livingAreaMax: "5", livingAreaUnit: "Dunum" }, 2)])
      expect(href).toContain("livingAreaUnit=Dunum");
  });

  it("allows repeatable keys as arrays", () => {
    const query = toApiQuery({ governorate: ["Damascus", "Aleppo"] });
    expect(query.getAll("governorate")).toEqual(["Damascus", "Aleppo"]);
  });

  it("takes only first value for non-repeatable keys", () => {
    const query = toApiQuery({ city: ["Damascus", "Aleppo"] });
    expect(query.getAll("city")).toEqual(["Damascus"]);
  });

  it("rejects invalid bbox", () => {
    const query = toApiQuery({ bbox: "invalid" });
    expect(query.has("bbox")).toBe(false);
  });

  it("accepts valid bbox", () => {
    const query = toApiQuery({ bbox: "33.0,36.0,34.0,37.0" });
    expect(query.get("bbox")).toBe("33.0,36.0,34.0,37.0");
  });
});

describe("pageHref", () => {
  it("builds search URL with page number", () => {
    const href = pageHref({ governorate: "Damascus" }, 2);
    expect(href).toContain("/search?");
    expect(href).toContain("page=2");
    expect(href).toContain("governorate=Damascus");
  });

  it("omits pageSize and livingAreaUnit", () => {
    const href = pageHref({ livingAreaMin: "50" }, 1);
    expect(href).not.toContain("pageSize");
    expect(href).not.toContain("livingAreaUnit");
  });
});

describe("firstValue", () => {
  it("returns string as-is", () => {
    expect(firstValue("hello")).toBe("hello");
  });

  it("returns first element of array", () => {
    expect(firstValue(["a", "b"])).toBe("a");
  });

  it("returns empty string for undefined", () => {
    expect(firstValue(undefined)).toBe("");
  });
});

describe("savedSearchQuery", () => {
  it("strips page and pageSize", () => {
    const query = savedSearchQuery({ governorate: "Damascus", page: "3" });
    expect(query).not.toContain("page=");
    expect(query).not.toContain("pageSize=");
    expect(query).toContain("governorate=Damascus");
  });
});

describe("savedSearchHref", () => {
  it("builds portal URL without livingAreaUnit", () => {
    const href = savedSearchHref("governorate=Damascus&livingAreaUnit=SquareMeter&livingAreaMin=50");
    expect(href).toContain("governorate=Damascus");
    expect(href).toContain("livingAreaMin=50");
    expect(href).not.toContain("livingAreaUnit");
  });

  it("returns /search for empty query", () => {
    expect(savedSearchHref("")).toBe("/search");
  });
});

describe("parseBbox", () => {
  it("parses valid bbox", () => {
    expect(parseBbox("33.0,36.0,34.0,37.0")).toEqual({ south: 33, west: 36, north: 34, east: 37 });
  });

  it("rejects too few parts", () => {
    expect(parseBbox("33.0,36.0")).toBeNull();
  });

  it("rejects out-of-range latitude", () => {
    expect(parseBbox("-91,0,0,0")).toBeNull();
  });

  it("rejects south >= north", () => {
    expect(parseBbox("35,36,34,37")).toBeNull();
  });

  it("rejects oversized box (> 8 degrees)", () => {
    expect(parseBbox("30,30,39,31")).toBeNull();
  });

  it("rejects non-numeric values", () => {
    expect(parseBbox("a,b,c,d")).toBeNull();
  });
});

describe("formatBbox", () => {
  it("formats bounds to comma-separated string", () => {
    expect(formatBbox({ south: 33.1234, west: 36.5678, north: 34.0001, east: 37.9999 }))
      .toBe("33.1234,36.5678,34.0001,37.9999");
  });

  it("rounds to 4 decimal places", () => {
    expect(formatBbox({ south: 33.12345678, west: 36, north: 34, east: 37 }))
      .toBe("33.1235,36,34,37");
  });
});
