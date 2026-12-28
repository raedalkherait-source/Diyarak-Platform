import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { dunumsText } from "@/lib/area";
import { parseListingForm, propertyFormValues, type ManagementProperty } from "@/lib/listingForm";

function parsed(area: Record<string, string>) {
  const form = new FormData();
  const values = {
    category: "Plot", governorate: "Aleppo", city: "حلب", transactionIntent: "Sell", publishingRole: "Owner",
    headline: "أرض للبيع", priceMode: "onRequest", ...area,
  };
  for (const [name, value] of Object.entries(values)) form.set(name, value);
  const result = parseListingForm(form);
  return result.ok ? (result.draft.property as Record<string, unknown>).livingArea : result.errors;
}

describe("areas in dunums (ADR-0228)", () => {
  it("are kept as they were typed", () => {
    expect(parsed({ livingArea: "٢٫٥", livingAreaUnit: "Dunum" })).toEqual({ value: 2.5, unit: "Dunum" });
    expect(parsed({ livingArea: "250", livingAreaUnit: "Dunum" })).toEqual({ value: 250, unit: "Dunum" });
    expect(parsed({ livingArea: "120", livingAreaUnit: "SquareMeter" })).toEqual({ value: 120, unit: "SquareMeter" });
    // From a form that was open during the update.
    expect(parsed({ livingArea: "120" })).toEqual({ value: 120, unit: "SquareMeter" });
    expect(parsed({ livingArea: "", livingAreaUnit: "Dunum" })).toBeUndefined();
  });

  it("have limits of their own", () => {
    expect(parsed({ livingArea: "10001", livingAreaUnit: "Dunum" })).toHaveProperty("livingArea");
    expect(parsed({ livingArea: "0", livingAreaUnit: "Dunum" })).toHaveProperty("livingArea");
    expect(parsed({ livingArea: "250000", livingAreaUnit: "SquareMeter" })).toEqual({ livingArea: expect.stringContaining("الدونم") });
    expect(parsed({ livingArea: "2", livingAreaUnit: "Acre" })).toHaveProperty("livingAreaUnit");
  });

  it("keep their unit when the property is edited", () => {
    const stored = { address: { city: "حلب" }, features: [], livingArea: { value: 2, unit: "Dunum" } } as unknown as ManagementProperty;
    expect(propertyFormValues(stored)).toMatchObject({ livingArea: "2", livingAreaUnit: "Dunum" });
    expect(propertyFormValues({ ...stored, livingArea: null })).toMatchObject({ livingArea: "", livingAreaUnit: "SquareMeter" });
  });

  it("are shown in square metres while typing", () => {
    expect(dunumsText("2.5")).toBe("= 2,500 م²");
    for (const typed of ["", "0", "abc", "10001"]) expect(dunumsText(typed)).toBe("");
  });

  it("are not taken for something typed", () => {
    expect(readFileSync(join(__dirname, "../lib/unsentListing.ts"), "utf8")).toContain('"livingAreaUnit"');
  });
});
