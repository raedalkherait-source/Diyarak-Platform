import { readdirSync, readFileSync } from "node:fs";
import { join, relative } from "node:path";
import { NextRequest } from "next/server";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { forwardedFor } from "@/lib/contact";
import { middleware } from "@/middleware";

vi.mock("server-only", () => ({}));

const portal = join(__dirname, "..");

/** An access token that expired a minute ago; only its payload is read here. */
const expired = `h.${Buffer.from(JSON.stringify({ exp: Math.floor(Date.now() / 1000) - 60 })).toString("base64url")}.s`;

const fetchMock = vi.fn<typeof fetch>();

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("the visitor's address", () => {
  it("is the one the nearest proxy added, or none", () => {
    expect(forwardedFor(new Headers({ "X-Forwarded-For": "198.51.100.1, 203.0.113.7" }))).toEqual({ "X-Forwarded-For": "203.0.113.7" });
    expect(forwardedFor(new Headers())).toEqual({});
  });

  // All renewals used to count as one client, so busy photo pages could use up the limit they
  // shared, and signed-in users were sent to the login page.
  it("goes with the renewal of a session", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 401 }));

    await middleware(
      new NextRequest("http://portal.test/my", {
        headers: { Cookie: `diyarak_session=${expired}; diyarak_refresh=refresh-1`, "X-Forwarded-For": "203.0.113.7" },
      }),
    );

    const [url, init] = fetchMock.mock.calls[0]!;
    expect(String(url)).toMatch(/\/api\/auth\/session\/refresh$/);
    expect((init?.headers as Record<string, string>)["X-Forwarded-For"]).toBe("203.0.113.7");
  });

  it("goes with every other request to the API", () => {
    const sources = ["app", "lib", "components"].flatMap((folder) =>
      readdirSync(join(portal, folder), { recursive: true, withFileTypes: true })
        .filter((entry) => entry.isFile() && /\.tsx?$/.test(entry.name))
        .map((entry) => join(entry.parentPath, entry.name)),
    );
    const callsApi = [join(portal, "middleware.ts"), ...sources]
      .map((path) => ({ path: relative(portal, path), source: readFileSync(path, "utf8") }))
      .filter(({ source }) => /\$\{(apiUrl|apiBaseUrl\(\))\}/.test(source));

    expect(callsApi.length).toBeGreaterThan(5);
    expect(callsApi.filter(({ source }) => !/forwardedFor\(|nearestForwardedFor\(/.test(source)).map(({ path }) => path)).toEqual([]);
  });
});
