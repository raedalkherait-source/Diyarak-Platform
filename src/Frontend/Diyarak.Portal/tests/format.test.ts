import { describe, expect, it } from "vitest";
import { formatNumber, formatPrice, formatArea, formatFloor, formatLocation, photoSrc } from "@/lib/format";

describe("formatNumber", () => {
  it("formats integers with group separators", () => {
    expect(formatNumber(1_500_000)).toBe("1,500,000");
  });

  it("formats decimals", () => {
    expect(formatNumber(99.5)).toBe("99.5");
  });

  it("formats zero", () => {
    expect(formatNumber(0)).toBe("0");
  });
});

describe("formatPrice", () => {
  it("formats SYP amount", () => {
    expect(formatPrice({ amount: 50000000, currency: "SYP", isOnRequest: false, rentPeriod: null })).toBe("50,000,000 ل.س جديدة");
  });

  it("formats USD amount", () => {
    expect(formatPrice({ amount: 120000, currency: "USD", isOnRequest: false, rentPeriod: null })).toBe("120,000 $");
  });

  it("returns on-request text when isOnRequest is true", () => {
    expect(formatPrice({ amount: 100, currency: "SYP", isOnRequest: true, rentPeriod: null })).toBe("السعر عند الاتصال");
  });

  it("returns on-request text when amount is null", () => {
    expect(formatPrice({ amount: null, currency: "SYP", isOnRequest: false, rentPeriod: null })).toBe("السعر عند الاتصال");
  });

  it("says what a rent is paid for (ADR-0224)", () => {
    const rent = (rentPeriod: string) => formatPrice({ amount: 300, currency: "USD", isOnRequest: false, rentPeriod });
    expect([rent("Month"), rent("Year"), rent("Day")]).toEqual(["300 $ شهرياً", "300 $ سنوياً", "300 $ يومياً"]);
  });

  it("uses currency code when no symbol mapping exists", () => {
    expect(formatPrice({ amount: 1000, currency: "TRY", isOnRequest: false, rentPeriod: null })).toBe("1,000 TRY");
  });
});

describe("formatArea", () => {
  it("returns empty string for null", () => {
    expect(formatArea(null)).toBe("");
  });

  it("formats square metres", () => {
    expect(formatArea({ value: 150, unit: "SquareMeter" })).toBe("150 م²");
  });
});

describe("formatFloor", () => {
  it("returns empty string for null floor", () => {
    expect(formatFloor(null, null)).toBe("");
  });

  it("formats ground floor", () => {
    expect(formatFloor(0, 5)).toBe("الطابق الأرضي من 5");
  });

  it("formats upper floor with building total", () => {
    expect(formatFloor(3, 10)).toBe("الطابق 3 من 10");
  });

  it("formats basement floor", () => {
    expect(formatFloor(-1, null)).toContain("القبو");
  });

  it("formats floor without building total", () => {
    expect(formatFloor(2, null)).toBe("الطابق 2");
  });
});

describe("formatLocation", () => {
  it("joins district and city", () => {
    expect(formatLocation({ district: "المزة", city: "دمشق", governorate: "Damascus", postalCode: null, approximate: null })).toBe("المزة، دمشق");
  });

  it("returns city alone when no district", () => {
    expect(formatLocation({ district: null, city: "حلب", governorate: "Aleppo", postalCode: null, approximate: null })).toBe("حلب");
  });
});

describe("photoSrc", () => {
  it("builds same-origin media path", () => {
    expect(photoSrc("abc-123", "photo-1")).toBe("/media/listings/abc-123/photos/photo-1");
  });

  it("encodes special characters", () => {
    expect(photoSrc("a/b", "c/d")).toBe("/media/listings/a%2Fb/photos/c%2Fd");
  });
});
