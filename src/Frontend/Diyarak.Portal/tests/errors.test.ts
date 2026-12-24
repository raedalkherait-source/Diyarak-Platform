import { describe, expect, it } from "vitest";
import { errorMessage } from "@/lib/errors";

describe("errorMessage", () => {
  it("returns mapped message for known code", () => {
    expect(errorMessage("identity.phone.invalid_phone_number")).toBe("رقم الهاتف غير صالح.");
  });

  it("returns rate limit message for 429", () => {
    expect(errorMessage(null, 429)).toBe("طلبات كثيرة. انتظر قليلاً ثم حاول مجدداً.");
  });

  it("returns not found message for 404", () => {
    expect(errorMessage(null, 404)).toBe("العنصر غير موجود.");
  });

  it("returns service unavailable message when the API is down or times out", () => {
    for (const status of [502, 503, 504]) {
      expect(errorMessage(null, status)).toBe("تعذر الاتصال بالخدمة حالياً. حاول مرة أخرى بعد قليل.");
    }
  });

  it("returns generic message for unknown code", () => {
    expect(errorMessage("unknown.code")).toBe("حدث خطأ غير متوقع. حاول مرة أخرى.");
  });

  it("returns generic message for null code and unknown status", () => {
    expect(errorMessage(null, 500)).toBe("حدث خطأ غير متوقع. حاول مرة أخرى.");
  });

  it("returns generic message for undefined code", () => {
    expect(errorMessage(undefined)).toBe("حدث خطأ غير متوقع. حاول مرة أخرى.");
  });

  it("prefers known code over status", () => {
    expect(errorMessage("market.listing_photo.too_large", 400)).toBe("حجم الصورة أكبر من 10 ميغابايت.");
  });

  it("explains a photo with too many pixels and how to fix it (ADR-0104)", () => {
    const message = errorMessage("market.listing_photo.too_many_pixels", 400);
    expect(message).toContain("50 ميغابكسل");
    expect(message).toContain("12 ميغابكسل لصور PNG");
    expect(message).toContain("JPEG");
  });
});
