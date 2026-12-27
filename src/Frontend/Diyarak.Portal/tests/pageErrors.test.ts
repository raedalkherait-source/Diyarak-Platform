import { readdirSync } from "node:fs";
import { join } from "node:path";
import { NextRequest } from "next/server";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { POST } from "@/app/api/page-error/route";
import { browserName, pageKind, plainMessage, recentPageErrors, recordPageError, reportFailedPage, timesText } from "@/lib/pageErrors";

const id = "0f8fad5b-d9cb-469f-a165-70867728950e";
const oldChrome = "Mozilla/5.0 (Linux; Android 9; SM-J530F) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/80.0.3987.99 Mobile Safari/537.36";
const day = 24 * 60 * 60 * 1000;

/** A time after all others, so that each test starts without errors. */
let now = Date.now();
beforeEach(() => {
  now += 3 * day;
  vi.useFakeTimers({ now });
});

describe("what is kept about a failed page", () => {
  it("knows every page of the portal, without the ids", () => {
    const pages = readdirSync(join(__dirname, "../app"), { recursive: true, encoding: "utf8" })
      .filter((file) => file.endsWith("page.tsx"))
      .map((file) => `/${file.split(/[\\/]/).slice(0, -1).filter((part) => !part.startsWith("(")).join("/")}`);
    expect(pages.length).toBeGreaterThan(25);
    for (const page of pages) expect(pageKind(page.replace("[id]", id))).toBe(page);
  });

  it.each(["/call-0999999999", "listings", "//evil.example", "/my/اتصل", `/${"my/".repeat(80)}`, 5, null, undefined])("drops %j, which is no page of ours", (path) =>
    expect(pageKind(path)).toBeNull());

  it.each([
    [oldChrome, "Chrome 80"],
    ["Mozilla/5.0 (iPhone; CPU iPhone OS 12_5_7 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/12.1.2 Mobile/15E148 Safari/604.1", "iPhone 12"],
    ["Mozilla/5.0 (X11; Linux x86_64; rv:115.0) Gecko/20100101 Firefox/115.0", "Firefox 115"],
    ["Mozilla/5.0 (Linux; Android 13) AppleWebKit/537.36 (KHTML, like Gecko) SamsungBrowser/23.0 Chrome/115.0.0.0 Mobile Safari/537.36", "Samsung Internet 23"],
    ["اتصل بنا", "متصفح غير معروف"],
    [null, "متصفح غير معروف"],
  ])("names the browser of %j", (agent, name) => expect(browserName(agent)).toBe(name));

  it("takes numbers and addresses out of the message", () => {
    expect(plainMessage("Failed\nfor 0944123456 at https://diyarak.app/my?q=1 شقة x")).toBe("Failed for (number) at (address) x");
    expect(plainMessage("x".repeat(900))).toHaveLength(200);
    expect(plainMessage({})).toBe("");
  });

  it("counts each kind for a day", () => {
    expect(recordPageError("/compare", "Chrome 80")).toBe(true);
    expect(recordPageError("/compare", "Chrome 80")).toBe(false);
    expect(recordPageError("/my", "Chrome 80")).toBe(true);
    expect(recentPageErrors().map(({ page, count }) => [page, count])).toEqual([["/compare", 2], ["/my", 1]]);
    vi.setSystemTime(now + day + 1);
    expect(recentPageErrors()).toEqual([]);
  });

  it("does not fill the memory or the log when somebody sends many", () => {
    let logged = 0;
    for (let minute = 0; minute < 10; minute++) {
      vi.setSystemTime(now + minute * 60_000);
      for (let index = 0; index < 200; index++) if (recordPageError("/", `Chrome ${minute * 200 + index}`)) logged++;
    }
    expect(logged).toBe(100);
    expect(recentPageErrors()).toHaveLength(100);
  });

  it.each([[1, "مرة واحدة"], [2, "مرتين"], [3, "3 مرات"], [10, "10 مرات"], [11, "11 مرة"], [100, "100 مرة"], [103, "103 مرات"]])("counts %i in words", (count, text) =>
    expect(timesText(count)).toBe(text));
});

describe("the report of a page", () => {
  const send = (body: string, headers: Record<string, string> = {}) =>
    POST(new NextRequest("http://localhost:3000/api/page-error", {
      method: "POST",
      body,
      headers: { origin: "http://localhost:3000", "user-agent": oldChrome, "content-length": String(body.length), ...headers },
    }));

  it("is logged once and counted, with nothing about the visitor", async () => {
    const log = vi.spyOn(console, "error").mockImplementation(() => {});
    for (let index = 0; index < 3; index++)
      expect((await send(JSON.stringify({ page: `/listings/${id}`, message: "TypeError: x is not a function" }))).status).toBe(204);
    expect(log.mock.calls).toEqual([["A page failed in a browser: /listings/[id] in Chrome 80: TypeError: x is not a function"]]);
    expect(recentPageErrors()).toMatchObject([{ page: "/listings/[id]", browser: "Chrome 80", count: 3 }]);
    log.mockRestore();
  });

  it.each<[string, string, Record<string, string>]>([
    ["another site", '{"page":"/"}', { origin: "https://evil.example" }],
    ["no browser", '{"page":"/"}', { "user-agent": "curl/8" }],
    ["too much", '{"page":"/"}', { "content-length": "5000" }],
    ["no JSON", "{", {}],
    ["nothing", "null", {}],
  ])("is dropped from %s", async (_, body, headers) => {
    expect((await send(body, headers)).status).toBe(204);
    expect(recentPageErrors()).toEqual([]);
  });

  it("is not sent for a lost connection or an error of the server", () => {
    const sent = vi.fn();
    vi.stubGlobal("window", { diyarakPageError: sent });
    reportFailedPage(Object.assign(new Error("Loading chunk 5 failed"), { name: "ChunkLoadError" }));
    for (const message of ["Load failed", "Failed to fetch", "network error", "NetworkError when attempting to fetch resource."]) reportFailedPage(new TypeError(message));
    reportFailedPage(Object.assign(new Error("An error occurred"), { digest: "123" }));
    expect(sent).not.toHaveBeenCalled();
    reportFailedPage(new TypeError("x is not a function"));
    expect(sent).toHaveBeenCalledExactlyOnceWith("TypeError: x is not a function");
    vi.unstubAllGlobals();
  });
});
