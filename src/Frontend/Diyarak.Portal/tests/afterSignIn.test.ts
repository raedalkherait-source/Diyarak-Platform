import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { rememberForSignIn, takeAfterSignIn } from "@/lib/afterSignIn";
import { savedSearchHref, savedSearchQuery } from "@/lib/search";
import { asParams } from "@/lib/widerSearch";

describe("what a visitor asked to save before signing in (ADR-0251)", () => {
  const stored = new Map<string, string>();
  beforeEach(() => {
    stored.clear();
    vi.useFakeTimers();
    vi.stubGlobal("sessionStorage", {
      getItem: (key: string) => stored.get(key) ?? null,
      setItem: (key: string, value: string) => void stored.set(key, value),
      removeItem: (key: string) => void stored.delete(key),
    });
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it("is taken once", () => {
    rememberForSignIn("favorite:1");
    expect(takeAfterSignIn("favorite:1")).toBe(true);
    expect(takeAfterSignIn("favorite:1")).toBe(false);
  });

  it("is only what was asked for, and only the last of it", () => {
    rememberForSignIn("favorite:1");
    rememberForSignIn("search:q=1");
    expect(takeAfterSignIn("favorite:1")).toBe(false);
    expect(takeAfterSignIn("search:q=1")).toBe(true);
  });

  it("is forgotten after half an hour", () => {
    rememberForSignIn("favorite:1");
    vi.advanceTimersByTime(30 * 60_000);
    expect(takeAfterSignIn("favorite:1")).toBe(false);
    expect(stored.size).toBe(0);
  });

  it("does no harm where the browser keeps nothing, or something else", () => {
    stored.set("diyarak_after_sign_in", "{");
    expect(takeAfterSignIn("favorite:1")).toBe(false);
    vi.stubGlobal("sessionStorage", undefined);
    expect(() => rememberForSignIn("favorite:1")).not.toThrow();
    expect(takeAfterSignIn("favorite:1")).toBe(false);
  });

  it("knows a search again on the page that signing in leads back to", () => {
    const query = savedSearchQuery({
      transactionIntent: "Rent", governorate: "Damascus", district: "المزة", q: "مصعد & مسبح", priceMin: "1000", priceMax: "٢٠٠٠", priceCurrency: "SYP",
      propertyFeature: ["WaterWell", "SecurityGuard"], livingAreaMin: "80", sort: "price_asc", bbox: "33.4,36.2,33.6,36.4", page: "3",
    });
    expect(savedSearchQuery(asParams(new URLSearchParams(savedSearchHref(query).split("?")[1])))).toBe(query);
  });
});
