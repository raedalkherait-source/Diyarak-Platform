import { describe, expect, it } from "vitest";
import { label, governorateLabels, categoryLabels, transactionIntentLabels, featureLabels } from "@/lib/labels";

describe("label", () => {
  it("returns Arabic label for known key", () => {
    expect(label(governorateLabels, "Damascus")).toBe("دمشق");
  });

  it("returns raw value for unknown key", () => {
    expect(label(governorateLabels, "Unknown")).toBe("Unknown");
  });

  it("returns empty string for null", () => {
    expect(label(governorateLabels, null)).toBe("");
  });

  it("returns empty string for undefined", () => {
    expect(label(governorateLabels, undefined)).toBe("");
  });
});

describe("label maps completeness", () => {
  it("governorateLabels has 14 Syrian governorates", () => {
    expect(Object.keys(governorateLabels)).toHaveLength(14);
  });

  it("categoryLabels has all property types", () => {
    expect(categoryLabels.Apartment).toBeTruthy();
    expect(categoryLabels.House).toBeTruthy();
    expect(categoryLabels.Plot).toBeTruthy();
    expect(categoryLabels.CommercialProperty).toBeTruthy();
  });

  it("transactionIntentLabels covers sell and rent", () => {
    expect(transactionIntentLabels.Sell).toBeTruthy();
    expect(transactionIntentLabels.Rent).toBeTruthy();
  });

  it("featureLabels has common features", () => {
    expect(featureLabels.Elevator).toBeTruthy();
    expect(featureLabels.AirConditioning).toBeTruthy();
    expect(featureLabels.Furnished).toBeTruthy();
  });
});
