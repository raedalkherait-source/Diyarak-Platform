import { describe, expect, it } from "vitest";
import { propertyFormValues, mergePropertyReplacement, type ManagementProperty } from "@/lib/listingForm";

const baseProperty: ManagementProperty = {
  propertyId: "prop-1",
  version: 3,
  category: "Apartment",
  address: {
    street: "شارع الحمرا",
    houseNumber: "12",
    postalCode: null,
    city: "دمشق",
    location: { latitude: 33.5138, longitude: 36.2765 },
    governorate: "Damascus",
    district: "المزة",
  },
  livingArea: { value: 120, unit: "SquareMeter" },
  totalRooms: 5,
  bedroomCount: 3,
  bathroomCount: 2,
  floorNumber: 2,
  buildingFloorCount: 6,
  legalTitleType: "Tabu",
  finishingLevel: "Finished",
  commercialSubtype: null,
  features: ["BalconyOrTerrace", "GarageOrParkingSpace"],
};

describe("propertyFormValues", () => {
  it("extracts all managed fields as strings", () => {
    const values = propertyFormValues(baseProperty);
    expect(values.governorate).toBe("Damascus");
    expect(values.city).toBe("دمشق");
    expect(values.district).toBe("المزة");
    expect(values.latitude).toBe("33.5138");
    expect(values.longitude).toBe("36.2765");
    expect(values.livingArea).toBe("120");
    expect(values.totalRooms).toBe("5");
    expect(values.bedroomCount).toBe("3");
    expect(values.bathroomCount).toBe("2");
    expect(values.floorNumber).toBe("2");
    expect(values.buildingFloorCount).toBe("6");
    expect(values.legalTitleType).toBe("Tabu");
    expect(values.finishingLevel).toBe("Finished");
  });

  it("returns empty strings for null fields", () => {
    const prop: ManagementProperty = {
      ...baseProperty,
      livingArea: null,
      totalRooms: null,
      legalTitleType: null,
      address: { ...baseProperty.address, location: null, district: null, governorate: null },
    };
    const values = propertyFormValues(prop);
    expect(values.livingArea).toBe("");
    expect(values.totalRooms).toBe("");
    expect(values.legalTitleType).toBe("");
    expect(values.latitude).toBe("");
    expect(values.longitude).toBe("");
    expect(values.district).toBe("");
    expect(values.governorate).toBe("");
  });

  it("filters features to only known labels", () => {
    const prop: ManagementProperty = {
      ...baseProperty,
      features: ["BalconyOrTerrace", "UnknownFeatureXYZ", "GarageOrParkingSpace"],
    };
    const values = propertyFormValues(prop);
    expect(values.features).toEqual(["BalconyOrTerrace", "GarageOrParkingSpace"]);
  });

  it("returns empty features array when none are known", () => {
    const prop: ManagementProperty = {
      ...baseProperty,
      features: ["UnknownA", "UnknownB"],
    };
    const values = propertyFormValues(prop);
    expect(values.features).toEqual([]);
  });
});

describe("mergePropertyReplacement", () => {
  const editedProperty: Record<string, unknown> = {
    category: "Apartment",
    address: {
      governorate: "Aleppo",
      city: "حلب",
      district: "العزيزية",
      location: { latitude: 36.2, longitude: 37.15 },
    },
    livingArea: { value: 150, unit: "SquareMeter" },
    totalRooms: 6,
    bedroomCount: 4,
    bathroomCount: 2,
    features: ["BalconyOrTerrace", "Elevator"],
  };

  it("preserves version from existing property", () => {
    const result = mergePropertyReplacement(baseProperty, editedProperty);
    expect(result.version).toBe(3);
  });

  it("preserves non-managed address fields (street, houseNumber)", () => {
    const result = mergePropertyReplacement(baseProperty, editedProperty);
    const addr = result.address as Record<string, unknown>;
    expect(addr.street).toBe("شارع الحمرا");
    expect(addr.houseNumber).toBe("12");
  });

  it("applies edited address fields", () => {
    const result = mergePropertyReplacement(baseProperty, editedProperty);
    const addr = result.address as Record<string, unknown>;
    expect(addr.governorate).toBe("Aleppo");
    expect(addr.city).toBe("حلب");
    expect(addr.district).toBe("العزيزية");
  });

  it("merges edited features with non-portal features", () => {
    const prop: ManagementProperty = {
      ...baseProperty,
      features: ["BalconyOrTerrace", "CustomServerFeature"],
    };
    const result = mergePropertyReplacement(prop, { ...editedProperty, features: ["Elevator"] });
    const features = result.features as string[];
    expect(features).toContain("Elevator");
    expect(features).toContain("CustomServerFeature");
  });

  it("uses existing category even if edited has different", () => {
    const result = mergePropertyReplacement(baseProperty, { ...editedProperty, category: "Villa" });
    expect(result.category).toBe("Apartment");
  });

  it("strips propertyId from result", () => {
    const result = mergePropertyReplacement(baseProperty, editedProperty);
    expect(result).not.toHaveProperty("propertyId");
  });

  it("replaces managed fields with edited values", () => {
    const result = mergePropertyReplacement(baseProperty, editedProperty);
    expect((result.livingArea as Record<string, unknown>).value).toBe(150);
    expect(result.totalRooms).toBe(6);
    expect(result.bedroomCount).toBe(4);
  });
});
