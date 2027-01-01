import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

type Reply = { ok: true; value: unknown; status?: number } | { ok: false; status: number; code: string | null };

const api = vi.hoisted(() => ({ managementFetch: vi.fn() }));
vi.mock("server-only", () => ({}));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));
vi.mock("next/navigation", async (original) => ({ ...(await original<object>()), useRouter: () => ({ refresh: vi.fn() }), usePathname: () => "/my" }));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));
vi.mock("@/lib/session", async (original) => ({ ...(await original<object>()), accountId: async () => "a" }));

const { default: MyAgencyPage } = await import("@/app/my/agency/page");
const { default: ManageListingPage } = await import("@/app/my/listings/[id]/page");
const { default: FavoritesPage } = await import("@/app/my/favorites/page");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const base = `/api/market/listings/${id}`;
const ok = (value: unknown): Reply => ({ ok: true, value });
const down: Reply = { ok: false, status: 503, code: null };
const missing: Reply = { ok: false, status: 404, code: null };

let replies: Record<string, Reply>;
const agency = {
  agencyId: id, version: 2, name: "مكتب الأمل", description: null, governorate: "Aleppo", city: "حلب", verificationStatus: "Verified",
  verificationNote: null, registrationNumber: "1", suspensionReason: null, reviewRequestedAt: null,
};
const listing = (status: string) => ({
  listingId: id, version: 3, status, headline: "شقة في حلب", price: null, closureReason: null,
  context: { publishingRole: "Owner", transactionIntent: "Sell" }, subject: { subjectId: "p1", subjectType: "market.property" },
});

beforeEach(() => {
  replies = {
    "/api/market/agency": ok(agency),
    "/api/market/quota": ok({ activePackage: null }),
    [base]: ok(listing("Published")),
    [`${base}/photos`]: ok({ items: [] }),
    [`${base}/statistics?days=30`]: down,
    [`${base}/promotion`]: ok({ featuredUntil: null }),
    [`/api/market/listings/review-before-publication?listingId=${id}`]: ok({ required: false, ownCopies: [] }),
    "/api/market/payments/catalog": ok({ products: [{ product: "p", days: 7, amount: 5, currency: "USD" }], methods: [{ method: "SyriatelCash", instructions: "x" }] }),
    "/api/market/payments/orders": ok({ items: [] }),
    "/api/market/properties/p1": missing,
  };
  api.managementFetch.mockImplementation(async (path: string) => {
    const reply = replies[path];
    if (!reply) throw new Error(`Unexpected call: ${path}`);
    return reply;
  });
});

const agencyPage = async () => renderToStaticMarkup(await MyAgencyPage({ searchParams: Promise.resolve({}) }));
const listingPage = async () => renderToStaticMarkup(await ManageListingPage({ params: Promise.resolve({ id }), searchParams: Promise.resolve({}) }));

describe("pages of an owner while the API fails (ADR-0201)", () => {
  it("offers a new agency only to who has none", async () => {
    replies["/api/market/agency"] = missing;
    expect(await agencyPage()).toContain("إنشاء صفحة المكتب");

    for (const status of [503, 429, 500]) {
      replies["/api/market/agency"] = { ok: false, status, code: null };
      const html = await agencyPage();
      expect(html).toContain("تعذر تحميل بيانات مكتبك الآن");
      expect(html).not.toContain("<form");
      expect(html).not.toContain("أنشئ صفحة لمكتبك");
    }
  });

  it("does not hide that closing the agency may end a package", async () => {
    expect(await agencyPage()).not.toContain("باقة فعّالة");
    replies["/api/market/quota"] = down;
    expect(await agencyPage()).toContain("إن كانت لديك باقة فعّالة فستُلغى");
  });

  it("calls a listing missing only when the API says so", async () => {
    replies[base] = missing;
    await expect(listingPage()).rejects.toMatchObject({ digest: "NEXT_HTTP_ERROR_FALLBACK;404" });
    replies[base] = down;
    expect(await listingPage()).toContain("الخدمة غير متاحة مؤقتاً");
  });

  it("does not call a listing one without photos", async () => {
    replies[base] = ok(listing("Draft"));
    let html = await listingPage();
    expect(html).toContain("لا توجد صور بعد");
    expect(html).toContain("ننصح بإضافة صورة");
    expect(html).toContain('type="file"');

    replies[`${base}/photos`] = down;
    html = await listingPage();
    expect(html).toContain("تعذر تحميل الصور");
    for (const text of ["لا توجد صور بعد", "ننصح بإضافة صورة", "(0)", 'type="file"']) expect(html).not.toContain(text);
    expect(html).toContain("نشر الإعلان");
  });

  it("asks for no payment while it cannot tell whether one waits already", async () => {
    const reference = 'name="reference"';
    expect(await listingPage()).toContain(reference);

    for (const path of ["/api/market/payments/orders", `${base}/promotion`, "/api/market/payments/catalog"]) {
      const before = replies[path]!;
      replies[path] = down;
      const html = await listingPage();
      expect(html).not.toContain(reference);
      expect(html).toContain("حدّث الصفحة قبل أن ترسل أي مبلغ");
      replies[path] = before;
    }

    // Where nothing is sold there is nothing to say.
    replies["/api/market/payments/catalog"] = ok({ products: [], methods: [] });
    replies["/api/market/payments/orders"] = down;
    expect(await listingPage()).not.toContain("تمييز");
  });

  it("says that the facts of the property are missing", async () => {
    expect(await listingPage()).not.toContain("تفاصيل العقار");
    replies["/api/market/properties/p1"] = down;
    expect(await listingPage()).toContain("تعذر تحميل تفاصيل العقار");
  });

  it("says that the ended favorites are missing", async () => {
    replies["/api/market/favorites?pageSize=100"] = ok({ items: [], hasMore: false });
    replies["/api/market/favorites/ended"] = down;
    const html = renderToStaticMarkup(await FavoritesPage({ searchParams: Promise.resolve({}) }));
    expect(html).toContain("تعذر تحميل ما بيع أو أُجّر");
  });
});
