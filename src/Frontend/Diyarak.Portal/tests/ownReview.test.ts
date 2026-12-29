import { afterEach, describe, expect, it, vi } from "vitest";

const session = vi.hoisted(() => ({ token: null as string | null }));
vi.mock("server-only", () => ({}));
vi.mock("next/headers", () => ({ headers: async () => new Headers({ "x-forwarded-for": "203.0.113.7" }) }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => session.token }));

const { getOwnReview } = await import("@/lib/ownReview");
const visitor = { signedIn: false, account: "", isOwner: false, review: null };

afterEach(() => {
  vi.unstubAllGlobals();
  session.token = null;
});

describe("somebody's own review on a public page (ADR-0255)", () => {
  it("is not asked for a visitor", async () => {
    const api = vi.fn();
    vi.stubGlobal("fetch", api);
    expect(await getOwnReview("1")).toEqual(visitor);
    expect(api).not.toHaveBeenCalled();
  });

  it("is what the API says", async () => {
    session.token = "token";
    vi.stubGlobal("fetch", async () => Response.json({ isOwner: true, review: null }));
    expect(await getOwnReview("1")).toEqual({ signedIn: true, account: "", isOwner: true, review: null });
  });

  it.each([401, 403])("makes a visitor of a session that has ended (%i), and leaves the page open", async (status) => {
    session.token = "token";
    vi.stubGlobal("fetch", async () => new Response(null, { status }));
    expect(await getOwnReview("1")).toEqual(visitor);
  });

  it("lets them write when the API does not answer", async () => {
    session.token = "token";
    vi.stubGlobal("fetch", async () => { throw new TypeError("fetch failed"); });
    expect(await getOwnReview("1")).toEqual({ signedIn: true, account: "", isOwner: false, review: null });
  });
});
