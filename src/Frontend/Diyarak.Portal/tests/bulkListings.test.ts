import { beforeEach, describe, expect, it, vi } from "vitest";
import { NextRequest } from "next/server";

const api = vi.hoisted(() => ({ managementFetch: vi.fn(), token: "owner-token" as string | null }));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => api.token }));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));

const { POST } = await import("@/app/my/listings/bulk/route");
const { bulkResultText } = await import("@/lib/bulkListings");

const origin = "http://localhost:3000";
const id = (n: number) => `6f1c0d0e-8025-4104-948b-${String(n).padStart(12, "0")}`;
const ok = { ok: true, value: null, status: 204 };

async function post(fields: [string, string][], from = origin): Promise<Response> {
  const body = new FormData();
  for (const [name, value] of fields) body.append(name, value);
  return POST(new NextRequest(`${origin}/my/listings/bulk`, { method: "POST", body, headers: { origin: from } }));
}

/** The parameters of the page the browser loads next. */
async function next(fields: [string, string][]): Promise<Record<string, string>> {
  const response = await post(fields);
  expect(response.status).toBe(303);
  const url = new URL(response.headers.get("location")!, origin);
  expect(url.pathname + url.hash).toBe("/my#list");
  return Object.fromEntries(url.searchParams);
}

const choose = (...drafts: number[]): [string, string][] => drafts.map((n) => ["draft", `${id(n)}:${n}`]);

beforeEach(() => {
  api.managementFetch.mockReset().mockResolvedValue(ok);
  api.token = "owner-token";
});

describe("the drafts chosen in the owner's list", () => {
  it("are published one by one, and the owner returns to the same list", async () => {
    api.managementFetch.mockResolvedValueOnce(ok).mockResolvedValueOnce({ ...ok, status: 202 });

    expect(await next([["action", "publish"], ["status", "Draft"], ["page", "2"], ...choose(1, 2, 2)])).toEqual({
      status: "Draft", page: "2", bulk: "publish", done: "1", submitted: "1",
    });
    expect(api.managementFetch.mock.calls).toEqual([
      [`/api/market/listings/${id(1)}/publish`, { method: "POST", json: { version: 1 } }],
      [`/api/market/listings/${id(2)}/publish`, { method: "POST", json: { version: 2 } }],
    ]);
  });

  it.each([
    [{ ok: false, status: 409, code: "market.listing.quota_exceeded" }, "market.listing.quota_exceeded"],
    [{ ok: false, status: 429, code: null }, "429"],
    [{ ok: false, status: 503, code: null }, "503"],
  ])("stop at a failure that all others would meet too: %j", async (failure, reason) => {
    api.managementFetch.mockResolvedValueOnce(ok).mockResolvedValueOnce(failure);
    expect(await next([["action", "publish"], ...choose(1, 2, 3, 4)])).toEqual({ bulk: "publish", done: "1", left: "3", reason });
    expect(api.managementFetch).toHaveBeenCalledTimes(2);
  });

  it("go on after a draft that cannot be published itself", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: false, status: 409, code: "market.listing.cannot_publish" });
    expect(await next([["action", "publish"], ...choose(1, 2, 3)])).toEqual({ bulk: "publish", done: "2", left: "1", reason: "market.listing.cannot_publish" });
  });

  it("are deleted only when the owner confirms it", async () => {
    expect(await next([["action", "delete"], ...choose(1, 2)])).toEqual({ bulk: "delete", left: "2", reason: "confirm_required" });
    expect(api.managementFetch).not.toHaveBeenCalled();

    expect(await next([["action", "delete"], ["confirm", "yes"], ...choose(1)])).toEqual({ bulk: "delete", done: "1" });
    expect(api.managementFetch).toHaveBeenCalledWith(`/api/market/listings/${id(1)}?version=1`, { method: "DELETE" });
  });

  it("are at most one page, and anything else in the form is left out", async () => {
    await next([["action", "publish"], ["draft", "../quota:1"], ["draft", id(1)], ["draft", `${id(1)}:0`], ...choose(...Array.from({ length: 30 }, (_, i) => i + 1))]);
    expect(api.managementFetch).toHaveBeenCalledTimes(20);
    for (const [path] of api.managementFetch.mock.calls) expect(path).toMatch(/^\/api\/market\/listings\/[0-9a-f-]{36}\/publish$/);
  });

  it("are not touched from another site, signed out, or without a known action", async () => {
    expect((await post([["action", "publish"], ...choose(1)], "https://elsewhere.example")).status).toBe(403);
    expect((await post([["action", "close"], ...choose(1)])).headers.get("location")).toBe("/my");
    api.token = null;
    expect((await post([["action", "publish"], ...choose(1)])).headers.get("location")).toBe("/login?next=/my");
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it.each([
    ["confirm", "unconfirmed", ["إعلانات أكّدت أنها ما زالت متاحة: 2."]],
    ["resume", "expired", ["إعلانات عادت إلى الظهور للزوار: 2."]],
  ])("or the listings that wait for the owner, with %s", async (action, box, lines) => {
    const query = await next([["action", action], ["status", "AwaitingConfirmation"], ...choose(3), [box, `${id(1)}:4`], [box, `${id(2)}:5`]]);
    expect(query).toEqual({ status: "AwaitingConfirmation", bulk: action, done: "2" });
    expect(api.managementFetch.mock.calls).toEqual([1, 2].map((n) => [`/api/market/listings/${id(n)}/${action}`, { method: "POST", json: {} }]));
    expect(bulkResultText(query)).toEqual({ lines, failed: false });
  });

  it("have a result that never shows text from the address", () => {
    expect(bulkResultText({})).toBeNull();
    expect(bulkResultText({ bulk: "publish" })).toEqual({ lines: ["لم تختر أي مسودة."], failed: true });
    const shown = bulkResultText({ bulk: "delete", done: "<b>", left: "1", reason: "constructor" })!;
    expect(shown.lines).toEqual(["مسودات بقيت كما هي: 1. حدث خطأ غير متوقع. حاول مرة أخرى."]);
  });
});
