import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { featureLabels } from "@/lib/labels";
import { managedPropertyKeys, parseListingForm } from "@/lib/listingForm";
import { hasFeature, hasField } from "@/lib/propertyKinds";

function parsed(category: string) {
  const form = new FormData();
  const values = {
    category, governorate: "Aleppo", city: "حلب", transactionIntent: "Sell", publishingRole: "Owner", headline: "عقار للبيع", priceMode: "onRequest",
    livingArea: "500", bedroomCount: "3", floorNumber: "2", constructionYear: "abc", legalTitleType: "GreenTitleDeed",
  };
  for (const [name, value] of Object.entries(values)) form.set(name, value);
  form.append("features", "Elevator");
  form.append("features", "WaterWell");
  return parseListingForm(form);
}

describe("what a kind of property is asked (ADR-0231)", () => {
  it("leaves out rooms and floors of land, also when they were typed before", () => {
    const land = parsed("Plot");
    expect(land.ok && land.draft.property).toEqual({
      category: "Plot", address: { governorate: "Aleppo", city: "حلب" }, livingArea: { value: 500, unit: "SquareMeter" },
      legalTitleType: "GreenTitleDeed", features: ["WaterWell"],
    });
    // The form keeps them, for whoever chooses another kind again.
    expect(land.values).toMatchObject({ bedroomCount: "3", features: ["Elevator", "WaterWell"] });
  });

  it("asks everything about a flat", () => {
    expect(parsed("Apartment")).toMatchObject({ ok: false, errors: { constructionYear: expect.any(String) } });
    for (const category of ["Apartment", "House", "InvestmentProperty", "CommercialProperty", ""]) {
      expect(managedPropertyKeys.every((name) => hasField(category, name))).toBe(true);
      expect(Object.keys(featureLabels).every((feature) => hasFeature(category, feature))).toBe(true);
    }
  });

  it("names only fields and features that exist", () => {
    const source = readFileSync(join(__dirname, "../lib/propertyKinds.ts"), "utf8");
    const names = [...source.matchAll(/"(\w+)"/g)].map(([, name]) => name!);
    for (const name of names) expect([...managedPropertyKeys, ...Object.keys(featureLabels)]).toContain(name);
  });
});
