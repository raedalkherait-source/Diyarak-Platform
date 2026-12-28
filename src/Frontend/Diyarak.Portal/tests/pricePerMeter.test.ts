import { describe, expect, it } from "vitest";
import type { PriceReportEntry } from "@/lib/api";
import { comparedWithMedian, medianPerMeterText, pricePerMeterText } from "@/lib/pricePerMeter";
import { unusualPriceText } from "@/lib/unusualPrices";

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

describe("the median in a place", () => {
  const entry = {
    area: "Damascus", propertyCategory: "Apartment", transactionIntent: "Sell", currency: "USD", medianPricePerSquareMeter: 1166.67, areaListingCount: 8,
  } as PriceReportEntry;
  const listing = { place: "Damascus", category: "Apartment", transactionIntent: "Sell", currency: "USD" };

  it("comes from listings that can be compared", () => {
    expect(medianPerMeterText([entry], listing)).toBe("1,167 $ (من 8 إعلانات)");
    expect(medianPerMeterText([{ ...entry, areaListingCount: 12 }], listing)).toBe("1,167 $ (من 12 إعلاناً)");
    for (const other of [{ place: "Homs" }, { place: null }, { category: "House" }, { transactionIntent: "Rent" }, { currency: "SYP" }])
      expect(medianPerMeterText([entry], { ...listing, ...other })).toBe("");
    expect(medianPerMeterText([{ ...entry, medianPricePerSquareMeter: null }], listing)).toBe("");
  });

  it("of rents is by the month", () => {
    expect(medianPerMeterText([{ ...entry, transactionIntent: "Rent", medianPricePerSquareMeter: 3.456 }], { ...listing, transactionIntent: "Rent" }))
      .toBe("3.46 $ شهرياً (من 8 إعلانات)");
  });
});

describe("the owner's price beside the median (ADR-0246)", () => {
  const entry = { area: "Homs", propertyCategory: "Apartment", transactionIntent: "Sell", medianPricePerSquareMeter: 500, areaListingCount: 5 };
  const entries = [{ ...entry, currency: "USD" }, { ...entry, currency: "SYP" }, { ...entry, transactionIntent: "Rent", currency: "USD", medianPricePerSquareMeter: 2 }] as PriceReportEntry[];
  const compare = (amount: number | null, currency = "USD", rentPeriod: string | null = null) =>
    comparedWithMedian(price(amount, rentPeriod, currency), area(100), entries, { place: "Homs", category: "Apartment", transactionIntent: rentPeriod ? "Rent" : "Sell" }, "حمص");

  it("is close, higher or lower", () => {
    expect(compare(51_000)).toEqual({ text: "سعر المتر في إعلانك قريب من الوسيط في حمص.", farOff: false });
    expect(compare(60_000)).toEqual({ text: "سعر المتر في إعلانك أعلى من الوسيط في حمص بنحو 20%.", farOff: false });
    expect(compare(35_000)?.text).toBe("سعر المتر في إعلانك أقل من الوسيط في حمص بنحو 30%.");
  });

  it("is most likely mistyped when it is far off, and in old pounds when it is a hundred times as high", () => {
    expect(compare(200_000)).toEqual({ text: "سعر المتر في إعلانك أعلى بكثير من الوسيط في حمص. تحقق من السعر والعملة والمساحة.", farOff: true });
    expect(compare(12_000)?.farOff).toBe(true);
    expect(compare(5_000_000)?.text).not.toContain("القديمة");
    expect(compare(5_000_000, "SYP")?.text).toContain("هل كتبت السعر بالليرة القديمة؟");
    expect(compare(500, "SYP")?.text).not.toContain("القديمة");
  });

  it("tells moderators what may be behind it", () => {
    const forModerator = (amount: number, currency = "USD") =>
      comparedWithMedian(price(amount, null, currency), area(100), entries, { place: "Homs", category: "Apartment", transactionIntent: "Sell" }, "حمص", true)?.text;
    expect(forModerator(51_000)).toBe("سعر المتر في الإعلان قريب من الوسيط في حمص.");
    expect(forModerator(5_000)).toBe("سعر المتر في الإعلان أقل بكثير من الوسيط في حمص. قد يكون في السعر أو المساحة خطأ، أو لا يكون العرض حقيقياً.");
    expect(forModerator(5_000_000, "SYP")).toContain("قد يكون السعر بالليرة القديمة.");
    const item = {
      listingId: "1", headline: null, transactionIntent: "Rent", price: price(120, "Year"), since: "2026-07-01T00:00:00Z",
      pricePerSquareMeter: 0.1, medianPricePerSquareMeter: 2, comparedListings: 4, governorate: "Homs", district: null,
    };
    expect(unusualPriceText(item)).toBe("أقل بكثير من المعتاد: سعر المتر 0.1 $ شهرياً، والوسيط في حمص 2 $ شهرياً (من 4 إعلانات).");
    expect(unusualPriceText({ ...item, pricePerSquareMeter: 9, district: "الوعر" })).toContain("أعلى بكثير من المعتاد: سعر المتر 9 $ شهرياً، والوسيط في الوعر");
  });

  it("compares rents by the month, and leaves out what cannot be compared", () => {
    expect(compare(200, "USD", "Month")?.text).toContain("قريب");
    expect(compare(2_400, "USD", "Year")?.text).toContain("قريب");
    expect(compare(20, "USD", "Day")).toBeNull();
    expect(compare(null)).toBeNull();
    expect(compare(50_000, "EUR")).toBeNull();
  });
});
