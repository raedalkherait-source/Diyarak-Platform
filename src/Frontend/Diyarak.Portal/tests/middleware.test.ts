import { readFileSync } from "node:fs";
import { NextRequest } from "next/server";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

vi.mock("server-only", () => ({}));

vi.stubEnv("DIYARAK_API_TIMEOUT_MS", "50");
const { middleware } = await import("@/middleware");

const origin = "http://localhost:3000";
const fetchMock = vi.fn<typeof fetch>();

function token(minutes: number): string {
  return `h.${btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + minutes * 60 }))}.s`;
}

function visit(path: string, cookies: Record<string, string>, method = "GET") {
  const cookie = Object.entries(cookies).map(([name, value]) => `${name}=${value}`).join("; ");
  return middleware(new NextRequest(`${origin}${path}`, { method, headers: { cookie } }));
}

const location = (response: Response) => response.headers.get("location");
const setCookies = (response: Response) => response.headers.getSetCookie().join("\n");
const answer = (status: number) => fetchMock.mockImplementation(async () => new Response("{}", { status }));

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("a sign-in that cannot be renewed right now (ADR-0114)", () => {
  async function expectWaiting(response: Response) {
    expect(response.status).toBe(503);
    expect(response.headers.get("retry-after")).toBe("10");
    expect(response.headers.get("cache-control")).toBe("no-store");
    expect(setCookies(response)).not.toContain("diyarak_refresh");
    const html = await response.text();
    expect(html).toContain("ما زلت مسجّل الدخول");
    expect(html).toContain('<meta http-equiv="refresh" content="10">');
    return html;
  }

  it.each([429, 500, 503])("waits instead of asking for a new sign-in when the API answers %d", async (status) => {
    answer(status);
    expect(await expectWaiting(await visit("/my", { diyarak_refresh: "r" }))).not.toContain("لم يُحفظ");
  });

  it("waits when the API is down or does not answer in time", async () => {
    fetchMock.mockRejectedValueOnce(new TypeError("fetch failed"));
    await expectWaiting(await visit("/my", { diyarak_refresh: "r" }));

    fetchMock.mockImplementationOnce((_url, init) => new Promise((_resolve, reject) => init!.signal!.addEventListener("abort", () => reject(init!.signal!.reason))));
    await expectWaiting(await visit("/admin", { diyarak_refresh: "r" }));
  });

  it("says that a form was not saved", async () => {
    answer(503);
    expect(await expectWaiting(await visit("/my/listings/x/status", { diyarak_refresh: "r" }, "POST"))).toContain("لم يُحفظ ما أرسلته");
  });

  it("retries once at once when another request renewed it, then waits", async () => {
    answer(409);
    const first = await visit("/my", { diyarak_refresh: "r" });
    expect(location(first)).toBe(`${origin}/my`);
    expect(setCookies(first)).toContain("diyarak_renew_retry=1");

    await expectWaiting(await visit("/my", { diyarak_refresh: "r", diyarak_renew_retry: "1" }));
  });

  it("lets public pages and a token that is still valid through", async () => {
    answer(503);
    expect((await visit("/faq", { diyarak_refresh: "r" })).headers.get("x-middleware-next")).toBe("1");
    expect((await visit("/my", { diyarak_refresh: "r", diyarak_session: token(1) })).headers.get("x-middleware-next")).toBe("1");
  });
});

describe("the login page", () => {
  it("is where an ended sign-in and a new visitor go", async () => {
    answer(401);
    const ended = await visit("/my/favorites", { diyarak_refresh: "r" });
    expect(location(ended)).toBe(`${origin}/login?next=%2Fmy%2Ffavorites`);
    expect(setCookies(ended)).toMatch(/diyarak_refresh=;/);

    expect(location(await visit("/my", {}))).toBe(`${origin}/login?next=%2Fmy`);
    expect(new URL(location(await visit("/my?status=AwaitingConfirmation", {}))!).searchParams.get("next")).toBe("/my?status=AwaitingConfirmation");
  });

  it("is skipped by those still signed in, unless the API refused their token", async () => {
    const signedIn = { diyarak_session: token(10) };
    expect(location(await visit("/login?next=/listings/a", signedIn))).toBe(`${origin}/listings/a`);
    expect(location(await visit("/login?next=//evil.example", signedIn))).toBe(`${origin}/my`);
    expect(location(await visit("/login?expired=1", signedIn))).toBeNull();
    expect(location(await visit("/login", {}))).toBeNull();
    expect(location(await visit("/login", signedIn, "POST"))).toBeNull();

    const expiresAt = new Date(Date.now() + 900_000).toISOString();
    fetchMock.mockImplementation(async () => Response.json({ accessToken: token(15), expiresAt, refreshToken: "r2", refreshTokenExpiresAt: expiresAt }));
    const renewed = await visit("/login?next=/my", { diyarak_refresh: "r" });
    expect(location(renewed)).toBe(`${origin}/my`);
    expect(setCookies(renewed)).toContain("diyarak_refresh=r2");
  });
});

it("the waiting page looks like the offline page", () => {
  const colours = (path: string) => readFileSync(new URL(path, import.meta.url), "utf8").match(/^ {2}:root.*$/gm);
  expect(colours("../lib/waitingPage.ts")).toHaveLength(2);
  expect(colours("../lib/waitingPage.ts")).toEqual(colours("../public/sw.js"));
});

describe("a form sent after the sign-in has ended (ADR-0142)", () => {
  const send = (headers: Record<string, string>) => middleware(new NextRequest(`${origin}/my/new`, { method: "POST", headers }));

  it("leads to the sign-in page and back, in the way that the form understands", async () => {
    const response = await send({ "next-action": "a" });
    expect(response.status).toBe(200);
    expect(response.headers.get("x-action-redirect")).toBe("/login?next=%2Fmy%2Fnew&expired=1;push");
  });

  it("redirects a plain form post as before", async () => {
    const response = await send({});
    expect(location(response)).toBe(`${origin}/login?next=%2Fmy%2Fnew`);
    expect(response.headers.get("x-action-redirect")).toBeNull();
  });
});
