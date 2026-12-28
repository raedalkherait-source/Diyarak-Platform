import { describe, expect, it } from "vitest";
import { availableFromText, isAvailabilityDate } from "@/lib/availability";
import { parseListingEditForm } from "@/lib/listingForm";

describe("the day a property becomes free", () => {
  it("is named until it comes in Damascus, and is «now» from then on", () => {
    // 22:30 on 28 February in UTC is 01:30 on 1 March in Damascus.
    expect(availableFromText("2027-03-01", new Date("2027-02-28T20:30:00Z"))).toMatch(/^1 .+ 2027$/);
    expect(availableFromText("2027-03-01", new Date("2027-02-28T22:30:00Z"))).toBe("الآن");
    expect(availableFromText(null, new Date())).toBe("");
  });

  it("can be five years ahead, or a real day in the past", () => {
    const now = new Date("2027-01-15T10:00:00Z");
    for (const day of ["2026-11-01", "2027-01-15", "2032-01-15"]) expect(isAvailabilityDate(day, now)).toBe(true);
    for (const day of ["2032-01-16", "0027-03-01", "2027-02-30", "2027-13-01", "soon"]) expect(isAvailabilityDate(day, now)).toBe(false);
  });

  it("is optional in the form, and cleared when it is emptied", () => {
    const of = (availableFromDate: string) => {
      const form = new FormData();
      const fields = { transactionIntent: "Rent", publishingRole: "Owner", headline: "شقة للإيجار", priceMode: "onRequest", availableFromDate };
      for (const [name, value] of Object.entries(fields)) form.set(name, value);
      const result = parseListingEditForm(form);
      return result.ok ? result.edit.availableFromDate : result.errors.availableFromDate;
    };
    expect(of("")).toBeNull();
    expect(of("2026-11-01")).toBe("2026-11-01");
    expect(of("0027-03-01")).toContain("تاريخاً صحيحاً");
  });
});
