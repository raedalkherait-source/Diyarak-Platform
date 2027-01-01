import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

const calls: { path: string; init?: { json?: unknown } }[] = [];
let detail: unknown;
vi.mock("server-only", () => ({}));
vi.mock("next/cache", () => ({ revalidatePath: () => {}, revalidateTag: () => {}, updateTag: () => {} }));
vi.mock("@/lib/managementApi", () => ({
  managementFetch: async (path: string, init?: { json?: unknown }) => {
    calls.push({ path, init });
    return { ok: true, value: path.endsWith("/unusual-prices") ? { items: [] } : detail };
  },
}));

const { default: ListingReviewPage } = await import("@/app/admin/listings/[id]/page");
const { moderate } = await import("@/app/admin/actions");
const { formatHours } = await import("@/lib/format");
const { parseModerationDetails } = await import("@/lib/moderation");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const page = async (status: string, featuredHoursPassed: number) => {
  detail = {
    listing: { listingId: id, status, publisherUserId: id, headline: "شقة", transactionIntent: "Sell", price: null, moderationNote: "خطأ", closureReason: null, reviewRequestedAt: null },
    openReports: [], property: null, photos: [], history: [], changes: null, description: null, featuredHoursPassed, publisherUsesStoppedNumber: false, photoCopies: [], stoppedPhotos: [], ownCopies: [],
  };
  return renderToStaticMarkup(await ListingReviewPage({ params: Promise.resolve({ id }) }));
};
const form = (fields: Record<string, string>) => {
  const data = new FormData();
  for (const [name, value] of Object.entries(fields)) data.set(name, value);
  return data;
};

beforeEach(() => void (calls.length = 0));

describe("featured time that a suspension took (ADR-0274)", () => {
  it("is offered to be given back, unticked, only when some was lost", async () => {
    const lost = await page("Suspended", 73);
    expect(lost).toContain("ما ضاع من تمييزه المدفوع (3 أيام)");
    expect(lost).toMatch(/<input type="checkbox" name="returnFeaturedTime"\/>/);
    expect(await page("Suspended", 0)).not.toContain("returnFeaturedTime");
    expect(await page("Published", 0)).not.toContain("returnFeaturedTime");
  });

  it("sends the answer only where the question was shown", async () => {
    await moderate(id, form({ action: "reinstate" }));
    await moderate(id, form({ action: "reinstate", featuredTime: "shown" }));
    await moderate(id, form({ action: "reinstate", featuredTime: "shown", returnFeaturedTime: "on" }));
    expect(calls.map((call) => call.init?.json)).toEqual([{}, { returnFeaturedTime: false }, { returnFeaturedTime: true }]);
  });

  it("is named in the log and in words", () => {
    expect(parseModerationDetails("featuredHoursReturned=73")).toEqual([{ key: "featuredHoursReturned", label: "ما أُعيد من مدة التمييز", value: "3 أيام" }]);
    expect([1, 2, 5, 30, 47, 48, 300].map(formatHours)).toEqual(["ساعة واحدة", "ساعتان", "5 ساعات", "30 ساعة", "47 ساعة", "يومان", "12 يوماً"]);
  });
});
