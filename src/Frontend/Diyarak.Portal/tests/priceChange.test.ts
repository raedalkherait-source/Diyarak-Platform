import { describe, expect, it } from "vitest";
import { priceChange } from "@/lib/priceChange";

const price = (amount: number | null, currency = "USD", rentPeriod: string | null = null) =>
  ({ isOnRequest: amount === null, amount, currency: amount === null ? null : currency, rentPeriod });

describe("the price of a saved listing (ADR-0226)", () => {
  it("went down or up", () => {
    expect(priceChange(price(50000), price(45000))).toEqual({ text: "انخفض السعر، وكان 50,000 $ عندما حفظته", lower: true });
    expect(priceChange(price(50000), price(55000))).toEqual({ text: "ارتفع السعر، وكان 50,000 $ عندما حفظته", lower: false });
  });

  it("only changed when the two cannot be compared", () => {
    for (const now of [price(null), price(900, "SYP"), price(300, "USD", "Month")]) {
      expect(priceChange(price(2400, "USD", "Year"), now)).toEqual({ text: "تغيّر السعر، وكان 2,400 $ سنوياً عندما حفظته", lower: false });
    }
  });
});
