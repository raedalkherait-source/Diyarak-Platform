import { describe, expect, it, vi } from "vitest";
vi.mock("server-only", () => ({}));
import type { PriceReportEntry, PriceReportResponse } from "@/lib/api";
import { comparedNearby, farOffPriceText, loadPriceReports, type PricedListing } from "@/lib/nearbyPrices";

const entry = (area: string, medianPricePerSquareMeter: number) =>
  ({ area, propertyCategory: "Apartment", transactionIntent: "Sell", currency: "USD", medianPricePerSquareMeter, areaListingCount: 5 }) as PriceReportEntry;
const load = async (governorate?: string) =>
  ({ entries: governorate === "Damascus" ? [entry("المزة", 1_000)] : governorate ? [] : [entry("Damascus", 100), entry("Homs", 500)] }) as unknown as PriceReportResponse;
const listing = (amount: number, governorate: string | null, district: string | null, area: number | null = 100): PricedListing => ({
  price: { isOnRequest: false, amount, currency: "USD", rentPeriod: null, isNegotiable: false },
  transactionIntent: "Sell",
  property: { category: "Apartment", livingArea: area ? { value: area, unit: "SquareMeter" } : null, address: { governorate, district } },
});

describe("prices of several listings", () => {
  it("loads each report once, and none for listings that cannot be compared", async () => {
    const loads = vi.fn(load);
    await loadPriceReports([listing(1, "Damascus", "المزة"), listing(1, "Damascus", "كفرسوسة"), listing(1, "Homs", null)], loads);
    expect(loads.mock.calls).toEqual([[undefined], ["Damascus"]]);
    loads.mockClear();
    expect((await loadPriceReports([listing(1, "Damascus", "المزة", null), listing(1, null, null), { ...listing(1, "Homs", null), price: null }], loads)).size).toBe(0);
    expect(loads).not.toHaveBeenCalled();
  });

  it("compares with the district first, and otherwise with the governorate", async () => {
    const usual = listing(110_000, "Damascus", "حي المزه");
    const low = listing(10_000, "Damascus", "المزة");
    const elsewhere = listing(10_000, "Damascus", "كفرسوسة");
    const homs = listing(5_000_000, "Homs", "الوعر");
    const reports = await loadPriceReports([usual, low, elsewhere, homs], load);
    expect(comparedNearby(usual, reports).map(({ name }) => name)).toEqual(["حي المزه", "دمشق"]);
    expect(farOffPriceText(usual, reports)).toBe("");
    expect(farOffPriceText(low, reports)).toContain("أقل بكثير من الوسيط في المزة");
    expect(farOffPriceText(elsewhere, reports)).toBe("");
    expect(farOffPriceText(homs, reports)).toContain("أعلى بكثير من الوسيط في حمص");
    expect(farOffPriceText(homs, new Map())).toBe("");
  });
});
