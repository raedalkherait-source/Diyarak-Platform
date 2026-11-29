import { describe, expect, it } from "vitest";
import { convertPrice } from "@/lib/currency";

describe("convertPrice", () => {
  const rate = 15000;

  it("converts USD to SYP", () => {
    expect(convertPrice(100, "USD", "SYP", rate)).toEqual({ amount: 1_500_000, currency: "SYP" });
  });

  it("converts SYP to USD", () => {
    expect(convertPrice(1_500_000, "SYP", "USD", rate)).toEqual({ amount: 100, currency: "USD" });
  });

  it("returns same currency when already matching", () => {
    expect(convertPrice(5000, "USD", "USD", rate)).toEqual({ amount: 5000, currency: "USD" });
  });

  it("returns null amount when amount is null", () => {
    expect(convertPrice(null, "USD", "SYP", rate)).toEqual({ amount: null, currency: "SYP" });
  });

  it("returns original when fromCurrency is null", () => {
    expect(convertPrice(500, null, "USD", rate)).toEqual({ amount: 500, currency: "USD" });
  });

  it("returns original for unknown currency pair", () => {
    expect(convertPrice(1000, "TRY", "USD", rate)).toEqual({ amount: 1000, currency: "TRY" });
  });

  it("rounds SYP to USD to two decimal places", () => {
    expect(convertPrice(10_000, "SYP", "USD", rate)).toEqual({ amount: 0.67, currency: "USD" });
  });
});
