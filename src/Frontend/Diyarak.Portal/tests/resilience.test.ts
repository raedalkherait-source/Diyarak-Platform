import { afterEach, describe, expect, it, vi } from "vitest";
import { ApiUnavailableError, fetchTextWithDeadline, fetchWithDeadline, orNull, orUnavailable, timeoutFrom, unavailable } from "@/lib/resilience";

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("timeoutFrom", () => {
  it("uses a positive configured value", () => {
    expect(timeoutFrom("2500", 8000)).toBe(2500);
  });

  it("falls back on missing, zero, negative or invalid values", () => {
    for (const value of [undefined, "", "0", "-5", "soon"]) expect(timeoutFrom(value, 8000)).toBe(8000);
  });
});

describe("fetchWithDeadline", () => {
  it("passes a deadline signal and returns the response", async () => {
    const fetchMock = vi.fn(async (_url: string, _init: RequestInit) => new Response("{}", { status: 200 }));
    vi.stubGlobal("fetch", fetchMock);

    const response = await fetchWithDeadline("http://api.test/api/x", { headers: { Accept: "application/json" } }, 1000);

    expect(response.status).toBe(200);
    const init = fetchMock.mock.calls[0]![1];
    expect(init.signal).toBeInstanceOf(AbortSignal);
    expect(init.headers).toEqual({ Accept: "application/json" });
  });

  it("turns a hanging API into ApiUnavailableError once the deadline passes", async () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    vi.stubGlobal(
      "fetch",
      (_url: string, init: RequestInit) =>
        new Promise((_resolve, reject) => init.signal!.addEventListener("abort", () => reject(init.signal!.reason))),
    );

    const started = Date.now();
    await expect(fetchWithDeadline("http://api.test/api/slow", {}, 50)).rejects.toThrow(/timed out after 50 ms/);
    expect(Date.now() - started).toBeLessThan(2000);
  });

  it("turns a network failure into a logged ApiUnavailableError", async () => {
    const log = vi.spyOn(console, "error").mockImplementation(() => {});
    vi.stubGlobal("fetch", async () => {
      throw new TypeError("fetch failed");
    });

    await expect(fetchWithDeadline("http://api.test/api/down", {}, 1000)).rejects.toBeInstanceOf(ApiUnavailableError);
    expect(log).toHaveBeenCalledWith(expect.stringContaining("/api/down failed: fetch failed"));
  });
});

describe("fetchTextWithDeadline", () => {
  it("returns the status and the body", async () => {
    vi.stubGlobal("fetch", async () => new Response("missing", { status: 404 }));

    await expect(fetchTextWithDeadline("http://api.test/api/x", {}, 1000)).resolves.toEqual({ status: 404, body: "missing" });
  });

  it("gives up on an API that answers but stops in the middle of the body", async () => {
    vi.spyOn(console, "error").mockImplementation(() => {});
    vi.stubGlobal("fetch", async (_url: string, init: RequestInit) => {
      const body = new ReadableStream({
        start(controller) {
          controller.enqueue(new TextEncoder().encode("{"));
          init.signal!.addEventListener("abort", () => controller.error(init.signal!.reason));
        },
      });
      return new Response(body);
    });

    await expect(fetchTextWithDeadline("http://api.test/api/stuck", {}, 50)).rejects.toThrow(/timed out after 50 ms/);
  });
});

describe("orUnavailable / orNull", () => {
  it("passes values through", async () => {
    await expect(orUnavailable(Promise.resolve(42))).resolves.toBe(42);
    await expect(orNull(Promise.resolve(null))).resolves.toBeNull();
  });

  it("maps ApiUnavailableError to the marker or null", async () => {
    await expect(orUnavailable(Promise.reject(new ApiUnavailableError("down")))).resolves.toBe(unavailable);
    await expect(orNull(Promise.reject(new ApiUnavailableError("down")))).resolves.toBeNull();
  });

  it("does not swallow other errors", async () => {
    await expect(orUnavailable(Promise.reject(new Error("bug")))).rejects.toThrow("bug");
  });
});
