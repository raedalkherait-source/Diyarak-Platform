import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { NextRequest } from "next/server";

type Reply = { ok: true; value: unknown } | { ok: false; status: number; code: string | null };

const api = vi.hoisted(() => ({ managementFetch: vi.fn(), token: "buyer-token" as string | null }));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => api.token }));

const { default: FavoritesPage } = await import("@/app/my/favorites/page");
const { GET, POST } = await import("@/app/my/favorites/remove/route");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const origin = "http://localhost:3000";
const firstPage = "/api/market/favorites?pageSize=100";
const secondPage = "/api/market/favorites?page=2&pageSize=100";
const endedPath = "/api/market/favorites/ended";

const published = (listingId: string) => ({
  listingId,
  headline: `إعلان ${listingId}`,
  context: { publishingRole: "Owner", transactionIntent: "Sell" },
  price: { isOnRequest: true, amount: null, currency: null },
  property: { category: "Apartment", livingArea: null, bedroomCount: null, floorNumber: null, location: { city: "دمشق", district: null, governorate: "Damascus" } },
  photos: [],
  featured: false,
});
const sold = { listingId: id, headline: "شقة في المزة", reason: "Sold", savedAt: "2026-12-01T09:00:00Z" };

async function render(replies: Record<string, Reply>, notice?: string): Promise<string> {
  api.managementFetch.mockImplementation(async (path: string) => {
    const reply = replies[path];
    if (!reply) throw new Error(`Unexpected call: ${path}`);
    return reply;
  });
  return renderToStaticMarkup(await FavoritesPage({ searchParams: Promise.resolve({ notice }) }));
}

const items = (...values: unknown[]): Reply => ({ ok: true, value: { items: values, hasMore: false } });
const refused: Reply = { ok: false, status: 503, code: null };

beforeEach(() => {
  api.managementFetch.mockReset();
  api.token = "buyer-token";
});

describe("saved listings", () => {
  it("shows which ones were sold or rented, each with a way to remove it (ADR-0113)", async () => {
    const html = await render({ [firstPage]: items(published("a")), [endedPath]: items(sold, { ...sold, listingId: "b", headline: "محل", reason: "Rented" }) });

    expect(html).toContain("إعلان a");
    const ended = html.slice(html.indexOf("بيعت أو أُجّرت"));
    expect(ended).toMatch(/تم البيع<\/span><h3><a href="\/listings\/042ecc0e-8025-4104-948b-3d89c06756ed">شقة في المزة<\/a>/);
    expect(ended).toMatch(/تم التأجير<\/span><h3><a href="\/listings\/b">محل<\/a>/);
    expect(ended).toContain('<form action="/my/favorites/remove" method="post"><button class="button secondary" type="submit" value="042ecc0e-8025-4104-948b-3d89c06756ed" name="listingId">');
  });

  it("says nothing about ended ones when there are none or they cannot be loaded", async () => {
    expect(await render({ [firstPage]: items(published("a")), [endedPath]: items() })).not.toContain("بيعت أو أُجّرت");

    const failed = await render({ [firstPage]: items(published("a")), [endedPath]: refused });
    expect(failed).toContain("إعلان a");
    expect(failed).not.toContain("بيعت أو أُجّرت");
  });

  it("still shows the ended ones when nothing else is saved", async () => {
    const html = await render({ [firstPage]: items(), [endedPath]: items(sold) });

    expect(html).toContain("لا إعلانات متاحة في مفضلتك الآن.");
    expect(html).toContain("شقة في المزة");
  });

  it("loads all 200, and says so when the rest is missing", async () => {
    const first: Reply = { ok: true, value: { items: [published("a")], hasMore: true } };

    const all = await render({ [firstPage]: first, [secondPage]: items(published("b")), [endedPath]: items() });
    expect(all).toContain("إعلان a");
    expect(all).toContain("إعلان b");
    expect(all).not.toContain("تعذر تحميل بقية المفضلة");

    const partial = await render({ [firstPage]: first, [secondPage]: refused, [endedPath]: items() });
    expect(partial).toContain("إعلان a");
    expect(partial).toContain("تعذر تحميل بقية المفضلة");
  });

  it("confirms a removal where the browser returns to", async () => {
    expect(await render({ [firstPage]: items(), [endedPath]: items() }, "removed")).toContain('<p id="notice" class="success" role="status" data-answer="true">تمت إزالة الإعلان من المفضلة.</p>');
    expect(await render({ [firstPage]: items(), [endedPath]: items() }, "other")).not.toContain('id="notice"');
  });
});

describe("removing an ended listing", () => {
  const post = (listingId: string, headers: Record<string, string> = { origin }) =>
    POST(new NextRequest(`${origin}/my/favorites/remove`, { method: "POST", body: new URLSearchParams({ listingId }), headers }));

  it("removes it and returns to the page", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: true, value: null }).mockResolvedValueOnce(refused);

    const removed = await post(id);
    expect(removed.status).toBe(303);
    expect(removed.headers.get("location")).toBe("/my/favorites?notice=removed#notice");
    expect(removed.headers.get("cache-control")).toBe("no-store");
    expect(api.managementFetch).toHaveBeenCalledWith(`/api/market/favorites/${id}`, { method: "DELETE" });

    expect((await post(id)).headers.get("location")).toBe("/my/favorites?notice=remove-failed#notice");
  });

  it("refuses posts from other sites and ids that are not one, before calling the API", async () => {
    expect((await post(id, { origin: "https://evil.example" })).status).toBe(403);
    expect((await post(id, {})).status).toBe(403);
    expect((await post("../account")).headers.get("location")).toBe("/my/favorites");
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("sends signed-out visitors and expired sessions to the login page", async () => {
    api.token = null;
    expect((await post(id)).headers.get("location")).toBe("/login?next=/my/favorites");

    api.token = "expired";
    api.managementFetch.mockRejectedValue(Object.assign(new Error("NEXT_REDIRECT"), { digest: "NEXT_REDIRECT;replace;/login?expired=1;307;" }));
    expect((await post(id)).headers.get("location")).toBe("/login?expired=1");
    expect(GET().headers.get("location")).toBe("/my/favorites");
  });
});
