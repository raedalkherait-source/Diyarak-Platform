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
    expect(result.edit.price).toEqual({ isOnRequest: false, amount: 75000, currency: "USD" });
    expect(result.edit.contact).toEqual({ allowCalls: true, allowWhatsApp: true });
    expect(result.edit.context).toEqual({ publishingRole: "Owner", transactionIntent: "Sell" });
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
    expect(result.edit.price).toEqual({ isOnRequest: false, amount: 500000000, currency: "SYP" });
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
