import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { decisionTexts, notificationsFrom as from, type DecisionNews, type FavoriteNews, type FeaturedNews, type ReviewNews, type SearchNews, type WaitingListings } from "@/lib/notifications";

const none = { received: [], answers: [] };
const noFavorites = { priceChanges: [], ended: [] };
const now = new Date("2026-12-29T10:00:00Z");
const notificationsFrom = (searches: SearchNews[], reviews: ReviewNews, favorites: FavoriteNews, featured: FeaturedNews = { items: [] }, decisions: DecisionNews = { items: [] }) => from(searches, reviews, favorites, featured, decisions, { items: [], total: 0 }, null, now);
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

  it("tells of the end of a featured period before and after it (ADR-0275)", () => {
    const of = (featuredUntil: string) => notificationsFrom([], none, noFavorites, { items: [{ listingId: "l1", headline: "شقة", featuredUntil }] })[0]!;
    const ending = of("2026-12-31T21:30:00Z");
    // The day in Damascus, where it is past midnight.
    expect(ending).toMatchObject({ title: "شقة", href: "/my/listings/l1#feature" });
    expect(ending.message).toMatch(/^تنتهي مدة تمييزه الجمعة، 1 كانون الثاني\./);
    const ended = of("2026-12-29T10:00:00Z");
    expect(ended.message).toContain("انتهت مدة تمييزه");
    expect(ended.id).toMatch(/-ended$/);
    expect(ending.id).toMatch(/-ending$/);
  });

  it("tells of the decisions of moderators, each once (ADR-0276)", () => {
    const of = (action: string, featuredHoursReturned: number | null = null) =>
      notificationsFrom([], none, noFavorites, undefined, { items: [{ id: "d1", action, pageId: "p1", name: "شقة", featuredHoursReturned }] })[0];
    expect(of("listingSuspended")).toMatchObject({ id: "decision-d1", title: "شقة", href: "/my/listings/p1" });
    expect(of("listingReinstated", 73)!.message).toBe("راجعت الإدارة إعلانك وأعادت نشره. أعدنا إليه ما ضاع من مدة تمييزه: 3 أيام.");
    expect(["paymentRejected", "projectApproved", "contractorRejected", "agencySuspended", "agencyPackageRevoked"].map((action) => of(action)!.href))
      .toEqual(["/my/listings/p1#feature", "/my/projects", "/my/contractor", "/my/agency", "/my"]);
    expect(of("somethingNew")).toBeUndefined();
  });

  it("has words for every decision that the API tells", () => {
    const source = readFileSync("../../Application/Diyarak.Market.Application/Moderation/DecisionNews.cs", "utf8");
    const told = [...source.slice(source.indexOf("Told ="), source.indexOf("];")).matchAll(/ModerationLogAction\.(\w+)/g)].map(([, name]) => name![0]!.toLowerCase() + name!.slice(1));
    expect(told.length).toBeGreaterThan(20);
    expect(Object.keys(decisionTexts).sort()).toEqual(told.sort());
  });

  it("asks to confirm listings, by name when it is one (ADR-0278)", () => {
    const waiting = (items: WaitingListings["items"], total = items.length) => from([], none, noFavorites, { items: [] }, { items: [] }, { items, total }, null, now);
    const asked = { listingId: "l1", status: "Published" as const, headline: "شقة", confirmedAt: "2026-11-05T10:00:00Z", confirmBy: "2027-01-03T10:00:00Z", expiredAt: null };
    const paused = { ...asked, listingId: "l2", status: "Paused" as const, confirmBy: null, expiredAt: "2026-12-28T10:00:00Z" };
    expect(waiting([asked])).toEqual([{ id: `waiting-l1-${asked.confirmedAt}`, title: "شقة", message: "هل ما زال متاحاً؟ أكّد ذلك قبل الأحد، 3 كانون الثاني، وإلا أوقفنا عرضه مؤقتاً.", href: "/my/listings/l1" }]);
    expect(waiting([paused])[0]!.message).toContain("أوقفنا عرضه مؤقتاً");
    expect(waiting([asked, paused], 25)).toMatchObject([{ id: `waiting-${paused.expiredAt}`, message: "عددها: 25. أكّد أنها ما زالت متاحة ليراها الزوار.", href: "/my?status=AwaitingConfirmation#list" }]);
    // Expiry is off, or the listing was featured since it was asked about.
    expect(waiting([{ ...asked, confirmBy: null }, { ...asked, confirmBy: "2027-02-20T10:00:00Z" }])).toEqual([]);
  });

  it("tells of a package in its last week", () => {
    const quota = (expiresAt: string) => from([], none, noFavorites, { items: [] }, { items: [] }, { items: [], total: 0 }, { quota: 20, activeListings: 3, remaining: 17, publishingStop: null, activePackage: { packageId: "p1", listingQuota: 20, expiresAt } }, now);
    expect(quota("2027-01-02T10:00:00Z")).toMatchObject([{ title: "باقة مكتبك تنتهي قريباً", href: "/contact" }]);
    expect(quota("2027-01-20T10:00:00Z")).toEqual([]);
  });
});
