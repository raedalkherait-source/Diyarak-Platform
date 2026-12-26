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

describe("fetchFromApi", () => {
  const notConnected = () => Object.assign(new TypeError("fetch failed"), { cause: { code: "ECONNREFUSED" } });
  const cutOff = () => Object.assign(new TypeError("fetch failed"), { cause: { code: "ECONNRESET" } });

  /** The function as it is in production, with an API that fails `failures` times. */
  async function setUp(failures: number, error: () => Error) {
    vi.useFakeTimers();
    vi.stubEnv("DIYARAK_API_RESTART_MS", "15000");
    vi.resetModules();
    let left = failures;
    const calls = vi.fn(async (_url: string, _init: RequestInit) => {
      if (left-- > 0) throw error();
      return new Response("{}", { status: 200 });
    });
    vi.stubGlobal("fetch", calls);
    const { fetchFromApi } = await import("@/lib/resilience");
    const send = async (init: RequestInit) => {
      const answer = fetchFromApi("http://api.test/api/x", init).then((response) => response.status, () => "failed");
      await vi.runAllTimersAsync();
      return answer;
    };
    return { calls, send, isUp: () => (left = 0) };
  }

  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllEnvs();
  });

  it("waits for an API that is being replaced, also with what somebody sends", async () => {
    for (const method of ["GET", "POST", "PUT", "DELETE"]) {
      const { calls, send } = await setUp(12, notConnected);
      expect(await send({ method, body: method === "POST" ? "{}" : undefined })).toBe(200);
      expect(calls).toHaveBeenCalledTimes(13);
    }
  });

  it("does not send again what the API may have received", async () => {
    const { calls, send } = await setUp(1, cutOff);
    expect(await send({ method: "POST", body: "{}" })).toBe("failed");
    expect(calls).toHaveBeenCalledTimes(1);
  });

  it("reads again after a cut connection", async () => {
    const { send } = await setUp(1, cutOff);
    expect(await send({})).toBe(200);
  });

  it("does not send a stream again, which can be read once", async () => {
    const { calls, send } = await setUp(1, notConnected);
    expect(await send({ method: "POST", body: new Blob(["x"]).stream() })).toBe("failed");
    expect(calls).toHaveBeenCalledTimes(1);
  });

  it("fails at once in a longer outage, and waits again after the API was back", async () => {
    const { calls, send, isUp } = await setUp(Infinity, notConnected);
    const start = performance.now();
    expect(await send({})).toBe("failed");
    expect(performance.now() - start).toBeGreaterThanOrEqual(15_000);

    calls.mockClear();
    expect(await send({})).toBe("failed");
    expect(calls).toHaveBeenCalledTimes(1);

    isUp();
    expect(await send({})).toBe(200);
    calls.mockImplementationOnce(async () => {
      throw notConnected();
    });
    expect(await send({})).toBe(200);
  });

  it("stops waiting when the deadline passes", async () => {
    const { calls, send } = await setUp(Infinity, notConnected);
    const deadline = new AbortController();
    setTimeout(() => deadline.abort(), 1000);
    expect(await send({ signal: deadline.signal })).toBe("failed");
    expect(calls.mock.calls.length).toBeLessThan(6);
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
