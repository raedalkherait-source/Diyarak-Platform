import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

type Reply = { ok: true; value: unknown } | { ok: false; status: number; code: string | null };

const calls: string[] = [];
let inFlight = 0;
let mostInFlight = 0;
const replies = new Map<string, Reply>();

vi.mock("@/lib/managementApi", () => ({
  managementFetch: async (path: string) => {
    calls.push(path);
    inFlight++;
    mostInFlight = Math.max(mostInFlight, inFlight);
    await new Promise((resolve) => setTimeout(resolve, 20));
    inFlight--;
    return replies.get(path) ?? { ok: true, value: { items: [], hasMore: false } };
  },
}));
vi.mock("@/app/admin/actions", () => ({ decideAgency: async () => {}, decidePayment: async () => {}, moderate: async () => {} }));

const { default: AdminPage } = await import("@/app/admin/page");

async function render(): Promise<string> {
  return renderToStaticMarkup(await AdminPage());
}

beforeEach(() => {
  calls.length = 0;
  inFlight = 0;
  mostInFlight = 0;
  replies.clear();
});

describe("the review panel", () => {
  it("makes its six API calls at once", async () => {
    replies.set("/api/moderation/access", { ok: true, value: { administrator: false } });

    await render();

    expect(calls).toHaveLength(6);
    expect(mostInFlight).toBe(6);
  });

  it("links administrators, and only them, to moderator management", async () => {
    replies.set("/api/moderation/access", { ok: true, value: { administrator: true } });
    expect(await render()).toContain('href="/admin/moderators"');

    replies.set("/api/moderation/access", { ok: true, value: { administrator: false } });
    expect(await render()).not.toContain('href="/admin/moderators"');
  });

  it("still turns away everyone who is not a moderator", async () => {
    for (const path of ["/api/moderation/queue", "/api/moderation/access"]) replies.set(path, { ok: false, status: 403, code: null });

    const html = await render();

    expect(html).toContain("مخصصة لفريق المراجعة فقط");
    expect(html).not.toContain('href="/admin/moderators"');
  });
});
