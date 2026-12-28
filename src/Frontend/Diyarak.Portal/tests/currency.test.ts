import { existsSync, readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { afterEach, describe, expect, it, vi } from "vitest";
import { convertedPrice, readRate, storedRate, storeRate } from "@/lib/currency";

const price = (amount: number | null, currency: string | null, isOnRequest = false, rentPeriod: string | null = null) => ({ amount, currency, isOnRequest, rentPeriod });

describe("a price in the other currency (ADR-0212)", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("is shown both ways at the rate the visitor typed", () => {
    expect(convertedPrice(price(100, "USD"), 118.5)).toBe("≈ 11,850 ل.س جديدة");
    expect(convertedPrice(price(1_500_000, "SYP"), 11_800)).toBe("≈ 127 $");
    expect(convertedPrice(price(10_000, "SYP"), 15_000)).toBe("≈ 0.67 $");
  });

  it("says what a rent is paid for", () => {
    expect(convertedPrice(price(300, "USD", false, "Year"), 100)).toBe("≈ 30,000 ل.س جديدة سنوياً");
  });

  it("is not shown without a rate, a price or a known currency", () => {
    expect(convertedPrice(price(100, "USD"), null)).toBeNull();
    expect(convertedPrice(price(null, "USD"), 118)).toBeNull();
    expect(convertedPrice(price(100, "USD", true), 118)).toBeNull();
    expect(convertedPrice(price(100, "TRY"), 118)).toBeNull();
    expect(convertedPrice(price(100, null), 118)).toBeNull();
  });

  it("reads a rate the way people type it", () => {
    expect(readRate("١١٨٫٥")).toBe(118.5);
    expect(readRate("11,800")).toBe(11_800);
    for (const wrong of ["", "0", "-5", "كثير"]) expect(readRate(wrong)).toBeNull();
  });

  it("has no rate until one is typed, and forgets it on request", () => {
    const kept = new Map<string, string>();
    vi.stubGlobal("localStorage", {
      getItem: (key: string) => kept.get(key) ?? null,
      setItem: (key: string, value: string) => kept.set(key, value),
      removeItem: (key: string) => kept.delete(key),
    });
    vi.stubGlobal("window", new EventTarget());
    expect(storedRate()).toBeNull();
    expect(storeRate(118)).toBe(true);
    expect(storedRate()).toBe(118);
    storeRate(null);
    expect(storedRate()).toBeNull();
  });

  it("says so when the browser keeps nothing", () => {
    const refuse = () => { throw new Error("blocked"); };
    vi.stubGlobal("localStorage", { getItem: refuse, setItem: refuse, removeItem: refuse });
    expect(storedRate()).toBeNull();
    expect(storeRate(118)).toBe(false);
  });
});

it("keeps no setting in the browser that no page reads (ADR-0212)", () => {
  const root = join(__dirname, "..");
  const files = ["app", "components", "lib"].flatMap((folder) =>
    readdirSync(join(root, folder), { recursive: true, encoding: "utf8" }).filter((name) => /\.tsx?$/.test(name)).map((name) => join(root, folder, name)));
  const text = files.map((file) => readFileSync(file, "utf8")).join("\n");
  for (const gone of ["diyarak_default_governorate", "diyarak_search_alerts", "diyarak_currency\""]) expect(text).not.toContain(gone);
  expect(existsSync(join(root, "app/my/searches/page.tsx"))).toBe(true);
});

it("names the new pound wherever a visitor chooses or reads pounds (ADR-0214)", () => {
  const root = join(__dirname, "..");
  const read = (file: string) => readFileSync(join(root, file), "utf8");
  for (const form of ["components/ListingForm.tsx", "components/EditListingForm.tsx", "app/search/page.tsx"]) {
    expect(read(form), form).toContain('<option value="SYP">ليرة سورية جديدة</option>');
  }
  for (const form of ["components/ListingForm.tsx", "components/EditListingForm.tsx"]) expect(read(form), form).toContain("{newPoundHint}");
  // The import refuses a pound that does not say which one it is, so the template must offer the full name.
  expect(read("lib/importTemplate.ts")).toContain('"ليرة سورية جديدة"');
  expect(read("../../Application/Diyarak.Market.Application/BulkImport/ImportWords.cs")).toContain('"ليرة سورية جديدة"');
});
