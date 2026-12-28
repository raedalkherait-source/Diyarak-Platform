import { describe, expect, it } from "vitest";
import { parseListingEditForm } from "@/lib/listingForm";

function form(entries: Record<string, string | string[]>): FormData {
  const data = new FormData();
  for (const [key, value] of Object.entries(entries))
    for (const item of Array.isArray(value) ? value : [value]) data.append(key, item);
  return data;
}

const validEdit: Record<string, string> = {
  transactionIntent: "Sell",
  publishingRole: "Owner",
  headline: "شقة للبيع في حلب",
  priceMode: "fixed",
  priceAmount: "75000",
  priceCurrency: "USD",
  allowCalls: "on",
  allowWhatsApp: "on",
  category: "Apartment",
  governorate: "Aleppo",
  city: "حلب",
};

describe("parseListingEditForm", () => {
  it("parses a valid edit form", () => {
    const result = parseListingEditForm(form(validEdit));
    expect(result.ok).toBe(true);
    if (!result.ok) return;
    expect(result.edit.headline).toBe("شقة للبيع في حلب");
    expect(result.edit.price).toEqual({ isOnRequest: false, amount: 75000, currency: "USD", rentPeriod: null, isNegotiable: false });
    expect(result.edit.contact).toEqual({ allowCalls: true, allowWhatsApp: true });
    expect(result.edit.context).toEqual({ publishingRole: "Owner", transactionIntent: "Sell" });
  });

  it("takes a description as it was typed, and none for an empty field", () => {
    const of = (description: string) => {
      const result = parseListingEditForm(form({ ...validEdit, description }));
      return result.ok ? result.edit.description : result.errors.description;
    };
    expect(of(" مع مصعد\r\n\r\nوشرفة ")).toBe("مع مصعد\n\nوشرفة");
    expect(of("فقرة\n\n \n\t\n\nفقرة")).toBe("فقرة\n\nفقرة");
    expect(of(" \r\n ")).toBeNull();
    // A line break counts once, as in the field and in the domain.
    expect(of("ش\r\n".repeat(1499) + "شش")).toHaveLength(3000);
    expect(of("ش".repeat(3001))).toContain("3000 حرف");
  });

  it("asks for the period of a rent that was saved without one (ADR-0224)", () => {
    const rent = { ...validEdit, transactionIntent: "Rent" };
    const missing = parseListingEditForm(form(rent));
    expect(missing.ok || Object.keys(missing.errors)).toEqual(["rentPeriod"]);
    const given = parseListingEditForm(form({ ...rent, rentPeriod: "Month" }));
    expect(given.ok && given.edit.price).toMatchObject({ rentPeriod: "Month" });
  });

  it("supports on-request pricing", () => {
    const result = parseListingEditForm(form({ ...validEdit, priceMode: "onRequest" }));
    expect(result.ok).toBe(true);
    if (!result.ok) return;
    expect(result.edit.price).toEqual({ isOnRequest: true });
  });

  it("sets contact to null when neither option selected", () => {
    const { allowCalls: _, allowWhatsApp: __, ...fields } = validEdit;
    const result = parseListingEditForm(form(fields));
    expect(result.ok).toBe(true);
    if (!result.ok) return;
    expect(result.edit.contact).toBeNull();
  });

  it("allows WhatsApp only", () => {
    const { allowCalls: _, ...fields } = validEdit;
    const result = parseListingEditForm(form(fields));
    expect(result.ok).toBe(true);
    if (!result.ok) return;
    expect(result.edit.contact).toEqual({ allowCalls: false, allowWhatsApp: true });
  });

  it("rejects invalid transaction intent", () => {
    const result = parseListingEditForm(form({ ...validEdit, transactionIntent: "Trade" }));
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.errors.transactionIntent).toBeTruthy();
  });

  it("rejects invalid publishing role", () => {
    const result = parseListingEditForm(form({ ...validEdit, publishingRole: "Nobody" }));
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.errors.publishingRole).toBeTruthy();
  });

  it("rejects headline shorter than 5 chars", () => {
    const result = parseListingEditForm(form({ ...validEdit, headline: "abc" }));
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.errors.headline).toBeTruthy();
  });

  it("rejects headline longer than 120 chars", () => {
    const result = parseListingEditForm(form({ ...validEdit, headline: "أ".repeat(121) }));
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.errors.headline).toBeTruthy();
  });

  it("rejects non-numeric price amount", () => {
    const result = parseListingEditForm(form({ ...validEdit, priceAmount: "مليون" }));
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.errors.priceAmount).toBeTruthy();
  });

  it("rejects unsupported currency", () => {
    const result = parseListingEditForm(form({ ...validEdit, priceCurrency: "EUR" }));
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(result.errors.priceCurrency).toBeTruthy();
  });

  it("accepts SYP currency", () => {
    const result = parseListingEditForm(form({ ...validEdit, priceCurrency: "SYP", priceAmount: "500000000" }));
    expect(result.ok).toBe(true);
    if (!result.ok) return;
    expect(result.edit.price).toEqual({ isOnRequest: false, amount: 500000000, currency: "SYP", rentPeriod: null, isNegotiable: false });
  });

  it("collects multiple errors at once", () => {
    const result = parseListingEditForm(form({
      ...validEdit,
      transactionIntent: "X",
      publishingRole: "Y",
      headline: "ab",
    }));
    expect(result.ok).toBe(false);
    if (result.ok) return;
    expect(Object.keys(result.errors).length).toBeGreaterThanOrEqual(3);
  });
});
