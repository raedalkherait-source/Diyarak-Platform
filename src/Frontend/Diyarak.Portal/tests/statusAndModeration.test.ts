import { describe, expect, it } from "vitest";
import { listingStatusLabels, closureReasonLabels, ownerListingStatusLabel } from "@/lib/status";
import { reportReasonLabels } from "@/lib/moderation";
import { label } from "@/lib/labels";

describe("listingStatusLabels", () => {
  it("covers all expected statuses", () => {
    const expected = ["Draft", "Published", "Paused", "Closed", "Suspended", "PendingReview"];
    for (const status of expected) {
      expect(listingStatusLabels).toHaveProperty(status);
    }
  });

  it("has non-empty Arabic labels", () => {
    for (const value of Object.values(listingStatusLabels)) {
      expect(value.length).toBeGreaterThan(0);
    }
  });

  it("works with the label helper", () => {
    expect(label(listingStatusLabels, "Draft")).toBe("مسودة");
    expect(label(listingStatusLabels, "Unknown")).toBe("Unknown");
  });
});

describe("closureReasonLabels", () => {
  it("covers all closure reasons", () => {
    const expected = ["Sold", "Rented", "Withdrawn"];
    for (const reason of expected) {
      expect(closureReasonLabels).toHaveProperty(reason);
    }
  });

  it("has non-empty Arabic labels", () => {
    for (const value of Object.values(closureReasonLabels)) {
      expect(value.length).toBeGreaterThan(0);
    }
  });
});

describe("reportReasonLabels", () => {
  it("covers all report reasons", () => {
    const expected = ["FraudOrScam", "IncorrectInformation", "AlreadySoldOrRented", "Duplicate", "InappropriateContent", "Other"];
    for (const reason of expected) {
      expect(reportReasonLabels).toHaveProperty(reason);
    }
  });

  it("has non-empty Arabic labels", () => {
    for (const value of Object.values(reportReasonLabels)) {
      expect(value.length).toBeGreaterThan(0);
    }
  });

  it("works with the label helper", () => {
    expect(label(reportReasonLabels, "FraudOrScam")).toBe("احتيال أو نصب");
  });
});

describe("ownerListingStatusLabel", () => {
  it("tells the owner a suspended listing is waiting for the review they asked for", () => {
    expect(ownerListingStatusLabel({ status: "Suspended", closureReason: null, reviewRequestedAt: null })).toBe("موقوف من الإدارة");
    expect(ownerListingStatusLabel({ status: "Suspended", closureReason: null, reviewRequestedAt: "2026-12-23T09:00:00Z" })).toBe("موقوف · بانتظار المراجعة");
  });

  it("names why a closed listing ended and falls back to the status label", () => {
    expect(ownerListingStatusLabel({ status: "Closed", closureReason: "Sold", reviewRequestedAt: null })).toBe("تم البيع");
    expect(ownerListingStatusLabel({ status: "Paused", closureReason: null })).toBe("متوقف مؤقتاً");
  });

  it("tells a listing paused because nobody confirmed it apart from one its owner paused (ADR-0110)", () => {
    expect(ownerListingStatusLabel({ status: "Paused", closureReason: null, expiredAt: "2026-12-25T03:00:00Z" })).toBe("متوقف · بانتظار تأكيدك");
    expect(ownerListingStatusLabel({ status: "Paused", closureReason: null, expiredAt: null })).toBe("متوقف مؤقتاً");
  });

  it("tells waiting and rejected listings apart from plain drafts (ADR-0108)", () => {
    expect(ownerListingStatusLabel({ status: "PendingReview", closureReason: null, reviewRequestedAt: "2026-12-24T10:00:00Z" })).toBe("بانتظار موافقة الإدارة");
    expect(ownerListingStatusLabel({ status: "Draft", closureReason: null, moderationNote: "الصور لعقار آخر" })).toBe("مسودة · لم توافق الإدارة على نشرها");
    expect(ownerListingStatusLabel({ status: "Draft", closureReason: null, moderationNote: null })).toBe("مسودة");
  });
});
