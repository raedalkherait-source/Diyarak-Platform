import { describe, expect, it } from "vitest";
import { likeListingValues, parseListingForm, type ManagementProperty, type ParseResult } from "@/lib/listingForm";

function buildForm(fields: Record<string, string | string[]>): FormData {
  const form = new FormData();
  for (const [key, value] of Object.entries(fields)) {
    if (Array.isArray(value)) {
      for (const v of value) form.append(key, v);
    } else {
      form.set(key, value);
    }
  }
  return form;
}

const validFields: Record<string, string | string[]> = {
  category: "Apartment",
  governorate: "Damascus",
  city: "دمشق",
  district: "المزة",
  transactionIntent: "Sell",
  publishingRole: "Owner",
  headline: "شقة للبيع في دمشق",
  priceMode: "fixed",
  priceAmount: "50000",
  priceCurrency: "USD",
  allowCalls: "on",
  allowWhatsApp: "on",
  contactPhone: "٠٩١٢ ٣٤٥ ٦٧٨",
};

describe("parseListingForm", () => {
  it("parses a valid form", () => {
    const result = parseListingForm(buildForm(validFields));
    expect(result.ok).toBe(true);
    if (result.ok) {
      expect(result.draft.listing.headline).toBe("شقة للبيع في دمشق");
      expect(result.draft.listing.price).toEqual({ isOnRequest: false, amount: 50000, currency: "USD", rentPeriod: null, isNegotiable: false });
      expect(result.draft.listing.contact).toEqual({ allowCalls: true, allowWhatsApp: true });
      expect(result.contactPhone).toBe("+963912345678");
    }
  });

  it("asks for a number only when visitors are to have one (ADR-0290)", () => {
    for (const contactPhone of ["", "011 222 3333"]) {
      const result = parseListingForm(buildForm({ ...validFields, contactPhone }));
      expect(result.ok ? null : Object.keys(result.errors)).toEqual(["contactPhone"]);
      expect(parseListingForm(buildForm({ ...validFields, contactPhone, allowCalls: "", allowWhatsApp: "" }))).toMatchObject({ ok: true, contactPhone: null });
    }
  });

  it("asks what a rent is paid for, and drops it for a sale and without a price (ADR-0224)", () => {
    const of = (fields: Record<string, string>) => {
      const result = parseListingForm(buildForm({ ...validFields, ...fields }));
      return result.ok ? result.draft.listing.price : result.errors;
    };
    for (const transactionIntent of ["Rent", "RentForLimitedPeriod"]) {
      expect(of({ transactionIntent, rentPeriod: "Year" })).toEqual({ isOnRequest: false, amount: 50000, currency: "USD", rentPeriod: "Year", isNegotiable: false });
      for (const rentPeriod of ["", "Week"]) expect(of({ transactionIntent, rentPeriod })).toEqual({ rentPeriod: "اختر عن أي مدة هذا الإيجار." });
      expect(of({ transactionIntent, priceMode: "onRequest" })).toEqual({ isOnRequest: true });
    }
    expect(of({ rentPeriod: "Month" })).toMatchObject({ rentPeriod: null });
    expect(of({ priceNegotiable: "on" })).toMatchObject({ isNegotiable: true });
    expect(of({ priceNegotiable: "on", priceMode: "onRequest" })).toEqual({ isOnRequest: true });
  });

  it("returns on-request price when priceMode is onRequest", () => {
    const result = parseListingForm(buildForm({ ...validFields, priceMode: "onRequest" }));
    expect(result.ok).toBe(true);
    if (result.ok) {
      expect(result.draft.listing.price).toEqual({ isOnRequest: true });
    }
  });

  it("rejects missing category", () => {
    const { category: _, ...fields } = validFields;
    const result = parseListingForm(buildForm(fields));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.errors.category).toBeTruthy();
  });

  it("rejects invalid governorate", () => {
    const result = parseListingForm(buildForm({ ...validFields, governorate: "InvalidGov" }));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.errors.governorate).toBeTruthy();
  });

  it("rejects too-short headline", () => {
    const result = parseListingForm(buildForm({ ...validFields, headline: "abc" }));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.errors.headline).toBeTruthy();
  });

  it("rejects invalid price amount", () => {
    const result = parseListingForm(buildForm({ ...validFields, priceAmount: "abc" }));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.errors.priceAmount).toBeTruthy();
  });

  it("rejects invalid currency", () => {
    const result = parseListingForm(buildForm({ ...validFields, priceCurrency: "EUR" }));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.errors.priceCurrency).toBeTruthy();
  });

  it("sets contact to null when neither calls nor WhatsApp", () => {
    const { allowCalls: _, allowWhatsApp: __, ...fields } = validFields;
    const result = parseListingForm(buildForm(fields));
    expect(result.ok).toBe(true);
    if (result.ok) expect(result.draft.listing.contact).toBeNull();
  });

  it("validates transaction intent", () => {
    const result = parseListingForm(buildForm({ ...validFields, transactionIntent: "Invalid" }));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.errors.transactionIntent).toBeTruthy();
  });

  it("validates publishing role", () => {
    const result = parseListingForm(buildForm({ ...validFields, publishingRole: "Invalid" }));
    expect(result.ok).toBe(false);
    if (!result.ok) expect(result.errors.publishingRole).toBeTruthy();
  });
});

describe("likeListingValues", () => {
  const now = new Date("2027-03-10T08:00:00Z");
  const property = {
    propertyId: "p", version: 3, category: "Apartment",
    address: { street: null, houseNumber: null, postalCode: null, city: "دمشق", location: { latitude: 33.5, longitude: 36.2 }, governorate: "Damascus", district: "المزة" },
    livingArea: { value: 120, unit: "SquareMeter" }, totalRooms: 4, bedroomCount: 2, bathroomCount: 1, floorNumber: 3, buildingFloorCount: 5,
    legalTitleType: "GreenTitleDeed", finishingLevel: null, commercialSubtype: null, features: ["Elevator"],
  } as ManagementProperty;
  const listing = {
    context: { publishingRole: "Agent", transactionIntent: "Rent" }, headline: "شقة في المزة", description: "قرب الحديقة",
    availableFromDate: "2027-06-01", price: { isOnRequest: false, amount: 300, currency: "USD", rentPeriod: "Month", isNegotiable: true },
    contact: { allowCalls: true, allowWhatsApp: false },
  } as Parameters<typeof likeListingValues>[0];

  it("takes over everything but the headline (ADR-0241)", () => {
    const values = likeListingValues(listing, property, now);
    expect(values).toMatchObject({
      headline: "", category: "Apartment", city: "دمشق", district: "المزة", floorNumber: "3", livingArea: "120", features: ["Elevator"],
      transactionIntent: "Rent", publishingRole: "Agent", description: "قرب الحديقة", priceMode: "known", priceAmount: "300", rentPeriod: "Month", priceNegotiable: "on",
      availableFromDate: "2027-06-01", allowCalls: "on", allowWhatsApp: "",
    });
  });

  it("leaves out a day that has come, and asks for a price that was never given", () => {
    expect(likeListingValues({ ...listing, availableFromDate: "2027-03-10" }, property, now).availableFromDate).toBe("");
    expect(likeListingValues({ ...listing, price: null }, property, now)).toMatchObject({ priceMode: "known", priceAmount: "" });
  });
});
