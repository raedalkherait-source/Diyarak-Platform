import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

type Reply = { ok: true; value: unknown } | { ok: false; status: number; code: string | null };

const calls: string[] = [];
let inFlight = 0;
let mostInFlight = 0;
const replies = new Map<string, Reply>();

const managementFetch = vi.fn(async (path: string) => {
  calls.push(path);
  inFlight++;
  mostInFlight = Math.max(mostInFlight, inFlight);
  // Every call waits, so calls made one after another never overlap.
  await new Promise((resolve) => setTimeout(resolve, 20));
  inFlight--;
  return replies.get(path) ?? { ok: true, value: { items: [] } };
});

const getPriceReport = vi.fn(async () => ({
  entries: [{ area: "Homs", propertyCategory: "Apartment", transactionIntent: "Sell", currency: "USD", medianPricePerSquareMeter: 500, areaListingCount: 5 }],
}));
vi.mock("server-only", () => ({}));
vi.mock("@/lib/api", () => ({ getPriceReport, orNull: (answer: Promise<unknown>) => answer }));
vi.mock("@/lib/managementApi", () => ({ managementFetch }));
vi.mock("@/lib/session", () => ({ accountId: async () => "u1" }));
vi.mock("@/app/my/actions", () => ({ logout: async () => {} }));

const { default: MyListingsPage } = await import("@/app/my/page");

async function render(params: Record<string, string> = {}): Promise<string> {
  return renderToStaticMarkup(await MyListingsPage({ searchParams: Promise.resolve(params) }));
}

const draft = (n: number) => ({ listingId: `id-${n}`, version: 3, status: "Draft", headline: `شقة ${n}`, context: null, price: null, closureReason: null });

beforeEach(() => {
  calls.length = 0;
  inFlight = 0;
  mostInFlight = 0;
  replies.clear();
  replies.set("/api/moderation/waiting", { ok: false, status: 403, code: null });
  replies.set("/api/market/quota", { ok: true, value: { quota: 5, activeListings: 0, remaining: 5, activePackage: null, publishingStop: null } });
  replies.set("/api/market/listings?pageSize=20", { ok: true, value: { items: [], hasMore: false, total: 0, statusCounts: {}, foundCounts: {} } });
  replies.set("/api/market/reviews/news", { ok: true, value: { received: [], answers: [] } });
  replies.set("/api/market/favorites/news", { ok: true, value: { priceChanges: [], ended: [] } });
  replies.set("/api/market/payments/news", { ok: true, value: { items: [] } });
  replies.set("/api/market/decisions/news", { ok: true, value: { items: [] } });
  managementFetch.mockClear();
});

describe("the account page", () => {
  it("makes its twelve API calls at once", async () => {
    replies.set("/api/moderation/waiting", { ok: false, status: 403, code: null });

    await render();

    expect(calls.sort()).toEqual([
      "/api/market/contact-phone",
      "/api/market/decisions/news",
      "/api/market/favorites/news",
      "/api/market/listings/review-before-publication",
      "/api/market/listings/statistics?days=30",
      "/api/market/listings?pageSize=20",
      "/api/market/listings?status=AwaitingConfirmation&pageSize=20",
      "/api/market/payments/news",
      "/api/market/quota",
      "/api/market/reviews/news",
      "/api/market/saved-searches",
      "/api/moderation/waiting",
    ]);
    expect(mostInFlight).toBe(12);
    expect(managementFetch).toHaveBeenCalledWith("/api/moderation/waiting", { allowForbidden: true });
  });

  it("says why the account may publish nothing (ADR-0310)", async () => {
    expect(await render()).not.toContain("أوقفت الإدارة النشر");
    replies.set("/api/market/quota", { ok: true, value: { quota: 5, activeListings: 0, remaining: 5, activePackage: null, publishingStop: { stoppedAt: "2027-01-01T08:00:00Z", reason: "إعلانات احتيالية" } } });
    expect(await render()).toContain("السبب: إعلانات احتيالية");
  });

  it("says when visitors have no number to call (ADR-0290)", async () => {
    const page = { items: [draft(1)], hasMore: false, total: 1, statusCounts: { Draft: 1 }, foundCounts: { Draft: 1 } };
    replies.set("/api/market/listings?pageSize=20", { ok: true, value: page });
    replies.set("/api/market/contact-phone", { ok: true, value: { phoneNumber: null } });
    expect(await render()).toContain('href="/my/settings#contact-phone"');

    replies.set("/api/market/contact-phone", { ok: true, value: { phoneNumber: "+963912345678" } });
    expect(await render()).not.toContain("#contact-phone");
  });

  it("counts all listings and leads to every page", async () => {
    replies.set("/api/market/listings?page=2&pageSize=20", {
      ok: true,
      value: { items: [draft(21)], hasMore: true, total: 150, statusCounts: { Draft: 148, Published: 2 }, foundCounts: { Draft: 148, Published: 2 } },
    });
    replies.set("/api/market/listings/statistics?days=30", { ok: true, value: { items: [{ listingId: "elsewhere", views: 7, contactReveals: 3 }] } });

    const html = await render({ page: "2" });

    expect(html).toContain("صفحة 2 من 8");
    expect(html).toContain('href="/my#list"');
    expect(html).toContain('href="/my?page=3#list"');
    expect(html).toContain("الكل (150)");
    expect(html).toContain('href="/my?status=Draft#list"');
    expect(html).toContain("منشورة (2)");
    expect(html).not.toContain("منتهية");
    // Views of listings on other pages count too.
    expect(html).toContain('<span class="dash-stat-number">7</span>');
  });

  it("says where each listing is, and which prices are far off before drafts are published together", async () => {
    const priced = (n: number, status: string, amount: number) => ({
      ...draft(n), status, context: { publishingRole: "Owner", transactionIntent: "Sell" },
      price: { isOnRequest: false, amount, currency: "USD", rentPeriod: null, isNegotiable: false },
      property: { category: "Apartment", livingArea: { value: 100, unit: "SquareMeter" }, address: { city: "حمص", governorate: "Homs", district: null } },
    });
    const page = (items: unknown[]) => replies.set("/api/market/listings?pageSize=20", {
      ok: true, value: { items, hasMore: false, total: items.length, statusCounts: { Draft: items.length }, foundCounts: { Draft: items.length } },
    });

    page([priced(1, "Draft", 5_000), priced(2, "Draft", 50_000), priced(3, "Published", 900_000), priced(4, "Closed", 1_000)]);
    const html = await render();
    expect(html).toContain("حمص · 100 م²");
    expect(html.match(/بكثير من الوسيط في حمص/g)).toHaveLength(2);
    expect(html).toContain("مسودات في هذه الصفحة سعرها بعيد عن المعتاد: 1.");
    expect(getPriceReport).toHaveBeenCalledTimes(1);

    page([priced(2, "Draft", 50_000), draft(5)]);
    expect(await render()).not.toContain("بعيد عن المعتاد");
  });

  it("keeps the filter while paging, and says when nothing matches", async () => {
    replies.set("/api/market/listings?status=Draft&pageSize=20", { ok: true, value: { items: [draft(1)], hasMore: true, total: 21, statusCounts: { Draft: 21 }, foundCounts: { Draft: 21 } } });
    expect(await render({ status: "Draft" })).toContain('href="/my?status=Draft&amp;page=2#list"');

    const query = new URLSearchParams({ q: "المزة", pageSize: "20" });
    replies.set(`/api/market/listings?${query}`, { ok: true, value: { items: [], hasMore: false, total: 0, statusCounts: { Draft: 21 }, foundCounts: {} } });
    const html = await render({ q: " المزة ", status: "Sold", page: "-1" });
    expect(html).toContain("لم نجد إعلاناً بهذه الكلمات.");
    expect(html).not.toContain("لم تنشر أي إعلان بعد");
  });

  it("searches within a status, and says where else the words are", async () => {
    const counts = { statusCounts: { Draft: 21, Published: 4, Closed: 1 }, foundCounts: { Draft: 2, Closed: 1 } };
    const text = encodeURIComponent("المزة");
    replies.set(`/api/market/listings?status=Draft&q=${text}&pageSize=20`, { ok: true, value: { items: [draft(1), draft(2)], hasMore: false, total: 2, ...counts } });
    replies.set(`/api/market/listings?status=Published&q=${text}&pageSize=20`, { ok: true, value: { items: [], hasMore: false, total: 0, ...counts } });

    const drafts = await render({ q: "المزة", status: "Draft" });
    expect(drafts).toContain('<input type="hidden" name="status" value="Draft"/><input type="search"');
    expect(drafts).toContain(`class="chip" href="/my?q=${text}#list">الكل (3)`);
    expect(drafts).toContain(`class="chip" href="/my?status=Closed&amp;q=${text}#list">منتهية (1)`);
    expect(drafts).not.toContain("منشورة (");
    expect(drafts).toContain("نتائج البحث عن «المزة» في «مسودات»: 2");
    expect(drafts).toContain('href="/my?status=Draft#list">امسح البحث');

    const published = await render({ q: "المزة", status: "Published" });
    expect(published).toContain("الكلمات موجودة في إعلانات بحالة أخرى.");
    expect(published).toContain(`href="/my?q=${text}#list">اعرضها (3)`);
    expect(published).toContain("منشورة (0)");
  });

  it("lets drafts be chosen, and says what became of them", async () => {
    replies.set("/api/market/listings?status=Draft&page=2&pageSize=20", {
      ok: true,
      value: { items: [draft(1), { ...draft(2), status: "Published" }], hasMore: false, total: 22, statusCounts: { Draft: 21, Published: 1 }, foundCounts: { Draft: 21, Published: 1 } },
    });

    const html = await render({ status: "Draft", page: "2", bulk: "publish", done: "3", left: "2", reason: "market.listing.quota_exceeded" });

    expect(html.match(/name="draft"/g)).toHaveLength(1);
    expect(html).toContain('value="id-1:3"');
    expect(html).toContain('name="page" value="2"');
    expect(html).toContain("إعلانات نُشرت: 3.");
    expect(html).toContain("مسودات بقيت كما هي: 2. وصلت إلى حد الإعلانات النشطة");
    expect(html).toContain("انشرها");
  });

  it("says beforehand when chosen drafts go to the moderators first", async () => {
    replies.set("/api/market/listings?pageSize=20", { ok: true, value: { items: [draft(1)], hasMore: false, total: 1, statusCounts: { Draft: 1 }, foundCounts: { Draft: 1 } } });
    replies.set("/api/market/listings/review-before-publication", { ok: true, value: { required: true } });
    const html = await render();
    expect(html).toContain("أرسلها للمراجعة");
    expect(html).not.toContain("انشرها");
  });

  it("links moderators to the review panel", async () => {
    replies.set("/api/moderation/waiting", { ok: true, value: { count: 4 } });

    const html = await render();

    expect(html).toContain('href="/admin"');
    expect(html).toContain("لوحة المراجعة (4)");
  });

  it("shows no link to anyone else, or when the check fails", async () => {
    replies.set("/api/moderation/waiting", { ok: false, status: 403, code: null });
    expect(await render()).not.toContain('href="/admin"');

    replies.set("/api/moderation/waiting", { ok: false, status: 503, code: null });
    const html = await render();
    expect(html).not.toContain('href="/admin"');
    expect(html).toContain('href="/my/settings"');
  });
});
