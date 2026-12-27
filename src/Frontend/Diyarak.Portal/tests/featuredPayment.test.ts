import { readFileSync } from "node:fs";
import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { FeaturedPaymentStatus, FeatureListingPanel, type PaymentOrderView } from "@/components/FeatureListingPanel";

const order = (status: PaymentOrderView["status"], decisionNote: string | null = null): PaymentOrderView => ({
  orderId: "o", listingId: "l", days: 7, amount: 50000, currency: "SYP", method: "BankTransfer", reference: "TX-1", status, decisionNote, createdAt: "2026-12-25T10:00:00Z",
});
const status = (props: Partial<Parameters<typeof FeaturedPaymentStatus>[0]>) =>
  renderToStaticMarkup(createElement(FeaturedPaymentStatus, { closed: false, featuredUntil: null, ...props }));
const panel = (latest?: PaymentOrderView) =>
  renderToStaticMarkup(createElement(FeatureListingPanel, {
    listingId: "l", featuredUntil: null, order: latest,
    catalog: { products: [{ product: "FeaturedListing7Days", days: 7, amount: 50000, currency: "SYP" }], methods: [{ method: "BankTransfer", instructions: "حوّل" }] },
  }));

describe("a payment for a listing visitors do not see (ADR-0115)", () => {
  it("still shows the owner that it is waiting, and that no paid day is lost", () => {
    const html = status({ order: order("Pending") });
    expect(html).toContain("طلب دفع قيد المراجعة");
    expect(html).toContain("<bdi>TX-1</bdi>");
    expect(html).toContain("فلا تضيع أيامه");
    expect(status({ order: order("Pending"), closed: true })).toContain("انتهى الإعلان، فلن يبدأ التمييز");
  });

  it("shows why it was rejected, and a period already running", () => {
    expect(status({ order: order("Rejected", "لم يصل المبلغ") })).toContain("رُفض الطلب السابق: لم يصل المبلغ");
    expect(status({ featuredUntil: "2027-01-01T00:00:00Z", order: order("Paid") })).toContain("مدة التمييز مستمرة حتى");
  });

  it("shows nothing without something to say", () => {
    expect(status({})).toBe("");
    expect(status({ order: order("Paid") })).toBe("");
    expect(status({ featuredUntil: "2027-01-01T00:00:00Z", closed: true })).toBe("");
  });
});

it("the order form shows a rejection only while it is the latest order", () => {
  expect(panel(order("Rejected", "لم يصل المبلغ"))).toContain("رُفض الطلب السابق: لم يصل المبلغ");
  expect(panel(order("Paid"))).not.toContain("رُفض");
  expect(panel(order("Pending"))).not.toContain("<form");
  expect(panel()).toContain("<form");
});

it("the owner's page shows a payment in every status after publication", () => {
  const page = readFileSync(new URL("../app/my/listings/[id]/page.tsx", import.meta.url), "utf8");
  expect(page).toContain('{isPublished || paymentUnknown ? null : <FeaturedPaymentStatus closed={value.status === "Closed"} featuredUntil={featuredUntil} order={latestOrder} />}');
  // Asked for in every such status; only the offer to buy needs a published listing.
  expect(page).toContain('isPublished ? managementFetch<PaymentCatalog>("/api/market/payments/catalog") : null,');
  expect(page).toMatch(/^ {10}managementFetch<\{ items: PaymentOrderView\[\] \}>\("\/api\/market\/payments\/orders"\),$/m);
});
