import { NextRequest } from "next/server";
import { renderToStaticMarkup } from "react-dom/server";
import { afterEach, describe, expect, it, vi } from "vitest";

vi.mock("server-only", () => ({}));
vi.mock("next/headers", () => ({ headers: async () => new Headers(), cookies: async () => ({ get: () => undefined }) }));

const { GET, POST } = await import("@/app/api/alerts/stop/route");
const reviews = await import("@/app/api/alerts/stop/reviews/route");
const { stopAlerts, stopReviewEmails } = await import("@/app/alerts/stop/actions");
const { default: StopReviewEmailsPage } = await import("@/app/alerts/stop/reviews/page");
const { default: StopAlertsPage } = await import("@/app/alerts/stop/page");

const address = "http://portal/api/alerts/stop?t=abc_-1";

describe("stopping alerts from a message (ADR-0291)", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("takes the request of the mailbox's own button", async () => {
    const api = vi.fn(async (_url: string, _init: RequestInit) => new Response(null, { status: 204 }));
    vi.stubGlobal("fetch", api);
    const answer = await POST(new NextRequest(address, { method: "POST", body: "List-Unsubscribe=One-Click", headers: { "Content-Type": "application/x-www-form-urlencoded" } }));
    expect(answer.status).toBe(200);
    expect(api.mock.calls[0]![0]).toMatch(/\/api\/market\/public\/saved-search-alerts\/stop$/);
    expect(api.mock.calls[0]![1].body).toBe('{"token":"abc_-1"}');
  });

  it("does the same for emails about reviews (ADR-0326)", async () => {
    const api = vi.fn(async (_url: string, _init: RequestInit) => new Response(null, { status: 204 }));
    vi.stubGlobal("fetch", api);
    const link = "http://portal/api/alerts/stop/reviews?t=abc_-1";
    expect(reviews.GET(new NextRequest(link)).headers.get("location")).toBe("/alerts/stop/reviews?t=abc_-1");
    expect(renderToStaticMarkup(await StopReviewEmailsPage({ searchParams: Promise.resolve({ t: "abc_-1" }) }))).toContain("أوقف رسائل التقييمات");
    expect(api).not.toHaveBeenCalled();

    expect((await reviews.POST(new NextRequest(link, { method: "POST" }))).status).toBe(200);
    expect((await stopReviewEmails("abc_-1", {}, new FormData())).stopped).toBe(true);
    expect(api).toHaveBeenCalledTimes(2);
    for (const call of api.mock.calls) {
      expect(call[0]).toMatch(/\/api\/market\/public\/review-emails\/stop$/);
      expect(call[1].body).toBe('{"token":"abc_-1"}');
    }
  });

  it.each([[400, 400], [429, 429], [500, 503]])("answers an API status of %i with %i, so the mailbox knows", async (api, answer) => {
    vi.stubGlobal("fetch", async () => new Response("{}", { status: api }));
    expect((await POST(new NextRequest(address, { method: "POST" }))).status).toBe(answer);
  });

  it("stops nothing when the address or the page is only opened", async () => {
    const api = vi.fn();
    vi.stubGlobal("fetch", api);
    expect(GET(new NextRequest(address)).headers.get("location")).toBe("/alerts/stop?t=abc_-1");
    expect(renderToStaticMarkup(await StopAlertsPage({ searchParams: Promise.resolve({ t: "abc_-1" }) }))).toContain("أوقف التنبيهات");
    expect(api).not.toHaveBeenCalled();
  });

  it("says what to do when the link does not work", async () => {
    vi.stubGlobal("fetch", async () => Response.json({ code: "market.saved_search.invalid_stop_link" }, { status: 400 }));
    expect((await stopAlerts("x", {}, new FormData())).error).toContain("عمليات البحث المحفوظة");
  });
});
