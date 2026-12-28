import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const getSessionToken = vi.fn<() => Promise<string | null>>();

vi.mock("@/lib/session", () => ({ getSessionToken }));
vi.mock("@/lib/managementApi", () => ({ apiBaseUrl: () => "http://api.test" }));

const { GET } = await import("@/app/my/export/route");

const fetchMock = vi.fn<typeof fetch>();
const request = new Request("http://portal.test/my/export", { headers: { "X-Forwarded-For": "203.0.113.7" } });

beforeEach(() => {
  getSessionToken.mockReset();
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("account data export route", () => {
  it("sends visitors without a session to sign in, without calling the API", async () => {
    getSessionToken.mockResolvedValue(null);

    const response = await GET(request);

    expect(response.status).toBe(303);
    expect(response.headers.get("Location")).toBe("/login?next=/my/settings");
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("passes the API's file through as an uncached attachment", async () => {
    getSessionToken.mockResolvedValue("access-token");
    fetchMock.mockResolvedValue(
      new Response('{"userId":"u"}', {
        headers: { "Content-Type": "application/json", "Content-Disposition": 'attachment; filename="diyarak-data-2026-12-21.json"' },
      }),
    );

    const response = await GET(request);

    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, init] = fetchMock.mock.calls[0]!;
    expect(url).toBe("http://api.test/api/account/export");
    const sent = init?.headers as Record<string, string>;
    expect(sent.Authorization).toBe("Bearer access-token");
    expect(sent["X-Forwarded-For"]).toBe("203.0.113.7");
    expect(response.status).toBe(200);
    expect(await response.text()).toBe('{"userId":"u"}');
    expect(response.headers.get("Content-Disposition")).toBe('attachment; filename="diyarak-data-2026-12-21.json"');
    expect(response.headers.get("Cache-Control")).toBe("private, no-store");
    // Safari shows what is called JSON (ADR-0261).
    expect(response.headers.get("Content-Type")).toBe("application/octet-stream");
  });

  it.each([401, 403])("sends an expired session (%i) back to sign in", async (status) => {
    getSessionToken.mockResolvedValue("access-token");
    fetchMock.mockResolvedValue(new Response(null, { status }));

    const response = await GET(request);

    expect(response.status).toBe(303);
    expect(response.headers.get("Location")).toBe("/login?expired=1&next=/my/settings");
  });

  it("returns to the settings page with a notice when the API fails", async () => {
    getSessionToken.mockResolvedValue("access-token");
    fetchMock.mockResolvedValue(new Response("{}", { status: 500 }));

    const response = await GET(request);

    expect(response.status).toBe(303);
    expect(response.headers.get("Location")).toBe("/my/settings?export=failed");
  });

  it("returns to the settings page with a notice when the API is unreachable", async () => {
    getSessionToken.mockResolvedValue("access-token");
    fetchMock.mockRejectedValue(new TypeError("fetch failed"));

    const response = await GET(request);

    expect(response.status).toBe(303);
    expect(response.headers.get("Location")).toBe("/my/settings?export=failed");
  });
});
