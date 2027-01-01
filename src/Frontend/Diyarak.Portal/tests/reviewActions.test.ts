import { describe, expect, it, vi } from "vitest";

const managementFetch = vi.hoisted(() => vi.fn());
vi.mock("server-only", () => ({}));
vi.mock("@/lib/managementApi", () => ({ managementFetch }));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));

const { replyToReview, submitReview } = await import("@/app/my/actions");

const form = (values: Record<string, string>) => {
  const data = new FormData();
  for (const [name, value] of Object.entries(values)) data.set(name, value);
  return data;
};
const review = form({ subjectId: "a1", subjectType: "agency", rating: "1" });

describe("a refused review says why (ADR-0324)", () => {
  it.each([
    ["market.review.too_many_today", 429, "كتبت 5 تقييمات خلال يوم"],
    ["market.publishing_stopped", 409, "أوقفت الإدارة النشر من حسابك"],
    ["market.review.already_reviewed", 409, "قيّمت هذا الملف من قبل"],
    [null, 503, "تعذر الاتصال بالخدمة"],
  ])("%s", async (code, status, text) => {
    managementFetch.mockResolvedValue({ ok: false, code, status });
    expect((await submitReview({}, review)).formError).toContain(text);
  });

  it("and so does a refused answer", async () => {
    managementFetch.mockResolvedValue({ ok: false, code: "market.publishing_stopped", status: 409 });
    const answer = await replyToReview("4f1c9a52-5a8e-4f43-9d7e-0c3b1b8e2a11", form({ reply: "شكراً" }));
    expect(answer).toEqual({ error: expect.stringContaining("أوقفت الإدارة النشر من حسابك") });
  });
});
