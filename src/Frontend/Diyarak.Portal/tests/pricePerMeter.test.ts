import { describe, expect, it } from "vitest";
import type { PriceReportEntry } from "@/lib/api";
import { medianPerMeterText, pricePerMeterText } from "@/lib/pricePerMeter";

const price = (amount: number | null, rentPeriod: string | null = null, currency = "USD") =>
  ({ isOnRequest: amount === null, amount, currency: amount === null ? null : currency, rentPeriod });
const area = (value: number, unit = "SquareMeter") => ({ value, unit });

describe("the price of a square metre (ADR-0227)", () => {
  it("is the price divided by the area in square metres", () => {
    expect(pricePerMeterText(price(100_000), area(120))).toBe("833 $");
    expect(pricePerMeterText(price(50_000), area(2, "Dunum"))).toBe("25 $");
    expect(pricePerMeterText(price(300, "Month"), area(90))).toBe("3.33 $ شهرياً");
    expect(pricePerMeterText(price(2_400, "Year"), area(100))).toBe("24 $ سنوياً");
  });

  it("is left out without a price or a sensible area", () => {
    expect(pricePerMeterText(price(null), area(100))).toBe("");
    expect(pricePerMeterText(price(100), null)).toBe("");
    expect(pricePerMeterText(price(100_000), area(9))).toBe("");
    expect(pricePerMeterText(price(100_000), area(100, "Acre"))).toBe("");
    expect(pricePerMeterText(price(1), area(10_000))).toBe("");
  });
});

describe("the median in the governorate", () => {
  const entry = {
    area: "Damascus", propertyCategory: "Apartment", transactionIntent: "Sell", currency: "USD", medianPricePerSquareMeter: 1166.67, areaListingCount: 8,
  } as PriceReportEntry;
  const listing = { governorate: "Damascus", category: "Apartment", transactionIntent: "Sell", currency: "USD" };

  it("comes from listings that can be compared", () => {
    expect(medianPerMeterText([entry], listing)).toBe("1,167 $ (من 8 إعلانات)");
    expect(medianPerMeterText([{ ...entry, areaListingCount: 12 }], listing)).toBe("1,167 $ (من 12 إعلاناً)");
    for (const other of [{ governorate: "Homs" }, { governorate: null }, { category: "House" }, { transactionIntent: "Rent" }, { currency: "SYP" }])
      expect(medianPerMeterText([entry], { ...listing, ...other })).toBe("");
    expect(medianPerMeterText([{ ...entry, medianPricePerSquareMeter: null }], listing)).toBe("");
  });

  it("of rents is by the month", () => {
    expect(medianPerMeterText([{ ...entry, transactionIntent: "Rent", medianPricePerSquareMeter: 3.456 }], { ...listing, transactionIntent: "Rent" }))
      .toBe("3.46 $ شهرياً (من 8 إعلانات)");
  });
});
