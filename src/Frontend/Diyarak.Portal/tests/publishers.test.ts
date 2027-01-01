import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { takenDown, type Publisher } from "@/lib/publishers";

const managementFetch = vi.hoisted(() => vi.fn());
vi.mock("server-only", () => ({}));
vi.mock("@/lib/managementApi", () => ({ managementFetch }));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));
vi.mock("next/navigation", () => ({
  redirect: (path: string) => { throw new Error(`redirect ${path}`); },
  notFound: () => { throw new Error("not found"); },
  useRouter: () => ({}),
}));

const { allowPublishing, clearNumber, restorePublishing, stopPublishing } = await import("@/app/admin/publishers/actions");
const { default: PublisherPage } = await import("@/app/admin/publishers/[id]/page");

const { default: ReviewsPage } = await import("@/app/admin/reviews/page");

const userId = "0b7f4f0e-3c55-4a0a-9a51-8f9c7b2d1e10";
const page = { id: "a1", name: "مكتب الشام", isVisible: true, isWaiting: false, isSuspended: false };
const publisher: Publisher = {
  userId,
  email: "name@example.test",
  createdAt: "2027-01-01T08:00:00Z",
  listingCounts: { Published: 2, Paused: 1, PendingReview: 1, Draft: 4 },
  listings: [{ listingId: "l1", headline: "شقة في المزة", status: "Published" }],
  agency: page,
  contractor: null,
  stop: null,
  restorable: 0,
  reviews: 0,
  latestReviews: [],
  isModerator: false,
  sameNumber: [],
};
const render = async (value: Publisher, result?: string) => {
  managementFetch.mockResolvedValue({ ok: true, value });
  return renderToStaticMarkup(await PublisherPage({ params: Promise.resolve({ id: userId }), searchParams: Promise.resolve({ result }) }));
};
const reason = (note: string) => {
  const form = new FormData();
  form.set("note", note);
  return form;
};

beforeEach(() => {
  managementFetch.mockReset();
});

describe("the reviews an account wrote (ADR-0323)", () => {
  const review = {
    reviewId: "r1", subjectType: "agency", subjectId: "a2", subjectName: "مكتب النور", rating: 1, comment: "سيئ",
    createdAt: "2027-01-01T09:00:00Z", reply: null, authorUserId: userId, authorIsStopped: true,
  };

  it("are listed with what they are about", async () => {
    expect(await render(publisher)).not.toContain("التقييمات التي كتبها");
    const html = await render({ ...publisher, reviews: 2, latestReviews: [review] });
    expect(html).toContain("التقييمات التي كتبها (2)");
    expect(html).toContain("هذه أحدث 1.");
    expect(html).toContain('href="/agencies/a2"');
    expect(html).not.toContain("حساب الكاتب");
  });

  it("lead from the list of all reviews to the account", async () => {
    const list = async (authorIsStopped: boolean) => {
      managementFetch.mockImplementation(async (path: string) =>
        ({ ok: true, value: { items: path.endsWith("/reported") ? [] : [{ ...review, authorIsStopped }], page: 1, hasMore: false } }));
      return renderToStaticMarkup(await ReviewsPage({ searchParams: Promise.resolve({}) }));
    };
    expect(await list(true)).toContain(`href="/admin/publishers/${userId}"`);
    expect(await list(true)).toContain("كاتبه موقوف");
    expect(await list(false)).not.toContain("كاتبه موقوف");
  });
});

describe("everything an account has published (ADR-0310)", () => {
  it("says what a stop takes down", () => {
    expect(takenDown(publisher)).toEqual([
      "إعلانات منشورة أو متوقفة مؤقتاً، عددها 3: تصبح موقوفة.",
      "إعلانات تنتظر الموافقة، عددها 1: تعود مسودات.",
      "المكتب: يختفي مع مشاريعه، ويفقد شارة التوثيق.",
    ]);
    expect(takenDown({ ...publisher, listingCounts: { Draft: 1 }, agency: { ...page, isVisible: false, isSuspended: true }, contractor: { ...page, isVisible: false, isWaiting: true }, reviews: 3 })).toEqual(["ملف المقاول: يعود مسودة.", "تقييمات كتبها، عددها 3: لا تظهر ولا تُحسب ما دام موقوفاً."]);
  });

  it("offers the stop, or the way back, and neither for a moderator", async () => {
    const open = await render(publisher, "stop");
    expect(open).toContain("إيقاف النشر وإخفاء كل ما سبق");
    expect(open).toContain("هذه أحدث 1.");
    // An old address does not claim a stop that is over.
    expect(open).not.toContain("أُوقف النشر من الحساب");

    const stopped = await render({ ...publisher, stop: { stoppedAt: "2027-01-01T09:00:00Z", reason: "احتيال" } }, "stop");
    expect(stopped).toContain("السماح بالنشر من جديد");
    expect(stopped).toContain("أُوقف النشر من الحساب");
    expect(stopped).not.toContain("إيقاف النشر وإخفاء");
    expect(stopped).not.toContain("كتب تقييمات");
    expect(await render({ ...publisher, reviews: 2, stop: { stoppedAt: "2027-01-01T09:00:00Z", reason: "احتيال" } })).toContain("كتب تقييمات عددها 2");

    expect(await render({ ...publisher, isModerator: true })).not.toContain("<form");
  });

  it("brings back the listings of a mistaken stop, when there are any (ADR-0321)", async () => {
    const stop = { stoppedAt: "2027-01-01T09:00:00Z", reason: "احتيال" };
    expect(await render({ ...publisher, stop })).not.toContain("كان الإيقاف خطأً");
    const html = await render({ ...publisher, stop, restorable: 12 });
    expect(html).toContain("كان الإيقاف خطأً: السماح وإعادة الإعلانات");
    expect(html).toContain("وعددها 12");
    expect(await render(publisher, "restore")).toContain("وعادت إعلاناته كما كانت");
    expect(await render({ ...publisher, agency: { ...page, isSuspended: true } }, "restore")).toContain("أعد المكتب");

    managementFetch.mockResolvedValue({ ok: true, value: null });
    await expect(restorePublishing(userId)).rejects.toThrow("result=restore");
    expect(managementFetch).toHaveBeenLastCalledWith(`/api/moderation/publishers/${userId}/allow`, { method: "POST", json: { restore: true }, allowForbidden: true });
  });

  it("shows whose number it is, and asks whether it is somebody else (ADR-0311)", async () => {
    const back = { ...publisher, sameNumber: [{ userId: "s1", email: "stopped@example.test", stoppedAt: "2027-01-01T09:00:00Z", reason: "احتيال" }] };
    const html = await render(back, "clear-number");
    expect(html).toContain("رقمه رقم حساب موقوف");
    expect(html).toContain('href="/admin/publishers/s1"');
    expect(html).toContain("هذا شخص آخر");
    expect(html).not.toContain("سُجّل أنه شخص آخر");
    expect(await render(publisher, "clear-number")).toContain("سُجّل أنه شخص آخر");

    managementFetch.mockResolvedValue({ ok: true, value: null });
    await expect(clearNumber(userId)).rejects.toThrow("result=clear-number");
    expect(managementFetch).toHaveBeenLastCalledWith(`/api/moderation/publishers/${userId}/clear-number`, { method: "POST", json: undefined, allowForbidden: true });
  });

  it("sends the decision, and answers in the form when it is refused", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: null });
    await expect(stopPublishing(userId, reason("احتيال"))).rejects.toThrow(`redirect /admin/publishers/${userId}?result=stop`);
    expect(managementFetch).toHaveBeenCalledWith(`/api/moderation/publishers/${userId}/stop`, { method: "POST", json: { note: "احتيال" }, allowForbidden: true });
    await expect(allowPublishing(userId)).rejects.toThrow("result=allow");

    managementFetch.mockResolvedValue({ ok: false, status: 409, code: "moderation.publishing.moderator" });
    expect(await stopPublishing(userId, reason("احتيال"))).toEqual({ error: expect.stringContaining("حساب مشرف") });
    managementFetch.mockClear();
    expect(await stopPublishing("../queue", reason("x"))).toEqual({ error: expect.any(String) });
    expect(managementFetch).not.toHaveBeenCalled();
  });
});
