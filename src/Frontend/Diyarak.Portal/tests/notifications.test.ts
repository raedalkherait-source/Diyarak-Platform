import { describe, expect, it } from "vitest";
import { notificationsFrom, type SearchNews } from "@/lib/notifications";

const none = { received: [], answers: [] };
const search: SearchNews = { searchId: "s1", name: "شقق حلب", lastSeenAt: "2026-12-01T10:00:00Z", newListingCount: 3, newListingCountCapped: false };

describe("the bell (ADR-0257)", () => {
  it("tells of new listings of a saved search, and again when there are more or after a visit", () => {
    const [first] = notificationsFrom([search, { ...search, searchId: "s2", newListingCount: 0 }], none);
    expect(first).toMatchObject({ title: "شقق حلب", message: "إعلانات جديدة: 3", href: "/my/searches" });
    expect(notificationsFrom([search], none)[0]!.id).toBe(first!.id);
    expect(notificationsFrom([{ ...search, newListingCount: 4 }], none)[0]!.id).not.toBe(first!.id);
    expect(notificationsFrom([{ ...search, lastSeenAt: "2026-12-05T10:00:00Z" }], none)[0]!.id).not.toBe(first!.id);
    expect(notificationsFrom([{ ...search, newListingCount: 100, newListingCountCapped: true }], none)[0]!.message).toContain("100+");
  });

  it("leads to reviews and to answers", () => {
    const item = { reviewId: "r1", subjectType: "Agency", subjectId: "a1", subjectName: "مكتب الأمل", rating: 2, at: "2026-12-02T10:00:00Z" };
    const [review, answer] = notificationsFrom([], { received: [item], answers: [{ ...item, subjectType: "Contractor", subjectId: "c1" }] });
    expect(review).toMatchObject({ title: "تقييم جديد: 2 من 5", href: "/agencies/a1#reviews" });
    expect(answer).toMatchObject({ title: "رد على تقييمك", href: "/contractors/c1#reviews" });
  });
});
