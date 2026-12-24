import { beforeEach, describe, expect, it, vi } from "vitest";

const fetchWithDeadline = vi.fn();
const requestHeaders = new Headers({ "user-agent": "Mozilla/5.0 (Linux; Android 10; K) Chrome/131.0.0.0 Mobile Safari/537.36" });

vi.mock("server-only", () => ({}));
vi.mock("next/headers", () => ({ headers: async () => requestHeaders }));
vi.mock("next/navigation", () => ({ redirect: vi.fn() }));
vi.mock("@/lib/session", () => ({ getSessionToken: vi.fn() }));
vi.mock("@/lib/resilience", () => ({
  ApiUnavailableError: class extends Error {},
  fetchWithDeadline,
  timeoutFrom: (_value: string | undefined, fallback: number) => fallback,
}));

const { publicPost } = await import("@/lib/managementApi");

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
