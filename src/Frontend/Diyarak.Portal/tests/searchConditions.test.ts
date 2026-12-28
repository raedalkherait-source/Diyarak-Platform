import { describe, expect, it } from "vitest";
import { forwardedSearchKeys } from "@/lib/search";
import { conditionsBesideName, describeWholeSearch, searchConditions } from "@/lib/widerSearch";

describe("the conditions of a search", () => {
  const params = {
    transactionIntent: "Sell", propertyCategory: "Apartment", governorate: "DamascusAndRif", priceMax: "50000", bedroomCountMin: "2",
    propertyFeature: ["Elevator", "BalconyOrTerrace"], sort: "price_asc", page: "3",
  };

  it("are named the most important first, and each can be taken back alone", () => {
    const conditions = searchConditions(params);
    expect(conditions.map(({ text }) => text)).toEqual([
      "نوع العرض: للبيع", "نوع العقار: شقة", "المحافظة: دمشق وريفها", "السعر: حتى 50,000 $", "غرف النوم: 2 على الأقل", "مصعد", "شرفة / تراس",
    ]);
    const left = (text: string) => new URL(conditions.find((condition) => condition.text === text)!.href, "https://example.com").searchParams;
    expect(left("السعر: حتى 50,000 $").has("priceMax")).toBe(false);
    expect(left("السعر: حتى 50,000 $").has("priceCurrency")).toBe(false);
    expect(left("السعر: حتى 50,000 $").get("sort")).toBe("price_asc");
    expect(left("السعر: حتى 50,000 $").has("page")).toBe(false);
    expect(left("المحافظة: دمشق وريفها").has("governorate")).toBe(false);
    expect(left("مصعد").getAll("propertyFeature")).toEqual(["BalconyOrTerrace"]);
    expect(left("مصعد").get("governorate")).toBe("DamascusAndRif");
    expect(searchConditions({ page: "2", sort: "price_asc" })).toEqual([]);
  });

  it("leave out no filter of the form", () => {
    const examples: Record<string, string> = {
      floorMin: "1", floorMax: "3", availableBy: new Date(Date.now() + 30 * 86_400_000).toISOString().slice(0, 10), negotiable: "true",
      bbox: "33,36,34,37", propertyFeature: "Elevator", propertyCategory: "CommercialProperty", commercialSubtype: "Retail",
    };
    // They mean something only beside others.
    const alone = ["priceCurrency", "livingAreaUnit", "sort", "page"];
    for (const key of forwardedSearchKeys.filter((key) => !alone.includes(key)))
      expect(searchConditions({ [key]: examples[key] ?? "1" }), key).toHaveLength(1);
  });

  it("are added to the name of a search when it does not say them", () => {
    expect(conditionsBesideName(params)).toEqual(["السعر: حتى 50,000 $", "غرف النوم: 2 على الأقل"]);
    expect(describeWholeSearch(params)).toBe("شقق للبيع في دمشق وريفها، المزايا: مصعد، شرفة / تراس، السعر: حتى 50,000 $، غرف النوم: 2 على الأقل");
    // The name of a search with a district leaves out the governorate, and one on the map both.
    expect(conditionsBesideName({ governorate: "Damascus", district: "المزة" })).toEqual(["المحافظة: دمشق"]);
    expect(conditionsBesideName({ governorate: "Damascus", bbox: "33,36,34,37" })).toEqual(["المحافظة: دمشق"]);
    expect(conditionsBesideName({ governorate: "Damascus" })).toEqual([]);
  });
});
