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

vi.mock("@/lib/managementApi", () => ({ managementFetch }));
vi.mock("@/app/my/actions", () => ({ logout: async () => {}, logoutEverywhere: async () => {} }));

const { default: MyListingsPage } = await import("@/app/my/page");

async function render(): Promise<string> {
  return renderToStaticMarkup(await MyListingsPage({ searchParams: Promise.resolve({}) }));
}

beforeEach(() => {
  calls.length = 0;
  inFlight = 0;
  mostInFlight = 0;
  replies.clear();
  replies.set("/api/market/quota", { ok: true, value: { quota: 5, activeListings: 0, remaining: 5, activePackage: null } });
  managementFetch.mockClear();
});

describe("the account page", () => {
  it("makes its five API calls at once", async () => {
    replies.set("/api/moderation/access", { ok: false, status: 403, code: null });

    await render();

    expect(calls.sort()).toEqual([
      "/api/market/listings/statistics?days=30",
      "/api/market/listings?pageSize=100",
      "/api/market/quota",
      "/api/market/saved-searches",
      "/api/moderation/access",
    ]);
    expect(mostInFlight).toBe(5);
    expect(managementFetch).toHaveBeenCalledWith("/api/moderation/access", { allowForbidden: true });
  });

  it("links moderators to the review panel", async () => {
    replies.set("/api/moderation/access", { ok: true, value: null });

    const html = await render();

    expect(html).toContain('href="/admin"');
    expect(html).toContain("لوحة المراجعة");
  });

  it("shows no link to anyone else, or when the check fails", async () => {
    replies.set("/api/moderation/access", { ok: false, status: 403, code: null });
    expect(await render()).not.toContain('href="/admin"');

    replies.set("/api/moderation/access", { ok: false, status: 503, code: null });
    const html = await render();
    expect(html).not.toContain('href="/admin"');
    expect(html).toContain('href="/my/settings"');
  });
});
