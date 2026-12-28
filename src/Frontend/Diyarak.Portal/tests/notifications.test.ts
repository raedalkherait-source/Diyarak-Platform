import { describe, expect, it } from "vitest";
import { notificationsFrom, type SearchNews } from "@/lib/notifications";

const none = { received: [], answers: [] };
const noFavorites = { priceChanges: [], ended: [] };
const search: SearchNews = { searchId: "s1", name: "شقق حلب", lastSeenAt: "2026-12-01T10:00:00Z", newListingCount: 3, newListingCountCapped: false };

describe("the bell (ADR-0257)", () => {
  it("tells of new listings of a saved search, and again when there are more or after a visit", () => {
    const [first] = notificationsFrom([search, { ...search, searchId: "s2", newListingCount: 0 }], none, noFavorites);
    expect(first).toMatchObject({ title: "شقق حلب", message: "إعلانات جديدة: 3", href: "/my/searches" });
    expect(notificationsFrom([search], none, noFavorites)[0]!.id).toBe(first!.id);
    expect(notificationsFrom([{ ...search, newListingCount: 4 }], none, noFavorites)[0]!.id).not.toBe(first!.id);
    expect(notificationsFrom([{ ...search, lastSeenAt: "2026-12-05T10:00:00Z" }], none, noFavorites)[0]!.id).not.toBe(first!.id);
    expect(notificationsFrom([{ ...search, newListingCount: 100, newListingCountCapped: true }], none, noFavorites)[0]!.message).toContain("100+");
  });

  it("leads to reviews and to answers", () => {
    const item = { reviewId: "r1", subjectType: "Agency", subjectId: "a1", subjectName: "مكتب الأمل", rating: 2, at: "2026-12-02T10:00:00Z" };
    const [review, answer] = notificationsFrom([], { received: [item], answers: [{ ...item, subjectType: "Contractor", subjectId: "c1" }] }, noFavorites);
    expect(review).toMatchObject({ title: "تقييم جديد: 2 من 5", href: "/agencies/a1#reviews" });
    expect(answer).toMatchObject({ title: "رد على تقييمك", href: "/contractors/c1#reviews" });
  });

  it("tells of a changed price once, and of what was sold (ADR-0258)", () => {
    const usd = (amount: number | null) => ({ isOnRequest: amount === null, amount, currency: amount === null ? null : "USD", rentPeriod: null, isNegotiable: false });
    const change = (amount: number | null) => notificationsFrom([], none, { priceChanges: [{ listingId: "l1", headline: "شقة", savedPrice: usd(50_000), price: usd(amount) }], ended: [] })[0]!;
    expect(change(45_000)).toMatchObject({ title: "شقة", href: "/listings/l1" });
    expect(change(45_000).message).toBe("انخفض السعر، وكان 50,000 $ عندما حفظته. السعر الآن: 45,000 $");
    expect(change(45_000).id).toBe(change(45_000).id);
    expect(change(44_000).id).not.toBe(change(45_000).id);
    expect(change(null).message).toContain("تغيّر السعر");
    const [sold] = notificationsFrom([], none, { priceChanges: [], ended: [{ listingId: "l2", headline: "محل", reason: "Sold" }] });
    expect(sold).toMatchObject({ title: "محل", message: "إعلان حفظته: تم البيع", href: "/listings/l2" });
  });
});
