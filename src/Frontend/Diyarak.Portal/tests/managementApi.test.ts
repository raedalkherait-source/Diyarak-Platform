import { beforeEach, describe, expect, it, vi } from "vitest";

const fetchWithDeadline = vi.fn();
const requestHeaders = new Headers({ "user-agent": "Mozilla/5.0 (Linux; Android 10; K) Chrome/131.0.0.0 Mobile Safari/537.36" });

vi.mock("server-only", () => ({}));
vi.mock("next/headers", () => ({ headers: async () => requestHeaders }));
vi.mock("next/navigation", () => ({ redirect: vi.fn((target: string) => { throw new Error(target); }) }));
const getSessionToken = vi.fn();
vi.mock("@/lib/session", () => ({ getSessionToken }));
vi.mock("@/lib/resilience", () => ({
  ApiUnavailableError: class extends Error {},
  fetchWithDeadline,
  timeoutFrom: (_value: string | undefined, fallback: number) => fallback,
}));

const { managementFetch, publicPost } = await import("@/lib/managementApi");

describe("publicPost", () => {
  beforeEach(() => {
    fetchWithDeadline.mockReset();
    fetchWithDeadline.mockImplementation(async () => new Response("{}", { status: 200 }));
  });

  it("forwards the visitor's User-Agent only when asked to", async () => {
    await publicPost("/api/auth/phone/verify", {}, { forwardUserAgent: true });
    await publicPost("/api/auth/phone/request", {});

    const sent = (fetchWithDeadline.mock.calls as [string, RequestInit][]).map(([, init]) => (init.headers as Record<string, string>)["User-Agent"]);
    expect(sent).toEqual([requestHeaders.get("user-agent"), undefined]);
  });
});

describe("a session that has ended (ADR-0252)", () => {
  beforeEach(() => {
    getSessionToken.mockResolvedValue("t");
    fetchWithDeadline.mockImplementation(async () => new Response("{}", { status: 401 }));
    requestHeaders.set("x-diyarak-page", "/search?governorate=Aleppo&q=1");
  });
  const failure = () => managementFetch("/api/x").catch((error: Error) => error.message);

  it.each([401, 403])("leads to the sign-in page and back to the page (%d)", async (status) => {
    fetchWithDeadline.mockImplementation(async () => new Response("{}", { status }));
    expect(await failure()).toBe("/login?expired=1&next=%2Fsearch%3Fgovernorate%3DAleppo%26q%3D1");
    getSessionToken.mockResolvedValue(null);
    expect(await failure()).toBe("/login?next=%2Fsearch%3Fgovernorate%3DAleppo%26q%3D1");
  });

  it("does not lead to another site", async () => {
    requestHeaders.set("x-diyarak-page", "//evil.example");
    expect(await failure()).toBe("/login?expired=1");
    requestHeaders.delete("x-diyarak-page");
    expect(await failure()).toBe("/login?expired=1");
  });
});
