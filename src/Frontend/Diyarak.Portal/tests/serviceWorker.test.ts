import { readFileSync } from "node:fs";
import { join } from "node:path";
import { createContext, runInContext } from "node:vm";
import { describe, expect, it, vi } from "vitest";

const source = readFileSync(join(__dirname, "..", "public", "sw.js"), "utf8");
const noConnection = () => Promise.reject(new TypeError("Failed to fetch"));

function start() {
  const handlers = new Map<string, (event: unknown) => void>();
  const caches = {
    keys: vi.fn(async () => ["diyarak-v3"]),
    delete: vi.fn(async () => true),
    open: vi.fn(),
  };
  const self = {
    addEventListener: (type: string, handler: (event: unknown) => void) => handlers.set(type, handler),
    skipWaiting: vi.fn(),
    clients: { claim: vi.fn(async () => undefined) },
    registration: { navigationPreload: { enable: vi.fn(async () => undefined) } },
  };
  const fetch = vi.fn(noConnection);
  runInContext(source, createContext({ self, caches, fetch, Response }));

  /** What the worker answers to a request; undefined when it leaves the request to the browser. */
  async function answer(request: { mode: string; method: string }, preloadResponse?: Promise<Response>) {
    let answered: Promise<Response> | undefined;
    preloadResponse?.catch(() => undefined);
    handlers.get("fetch")!({ request, preloadResponse, respondWith: (value: Promise<Response>) => (answered = value) });
    return answered;
  }

  async function activate() {
    let done: Promise<void> | undefined;
    handlers.get("activate")!({ waitUntil: (value: Promise<void>) => (done = value) });
    await done;
  }

  return { answer, activate, caches, self, fetch };
}

const openPage = { mode: "navigate", method: "GET" };

describe("service worker", () => {
  it("answers a page that cannot be loaded with a page that needs nothing else", async () => {
    const worker = start();
    for (const preload of [undefined, noConnection()]) {
      const response = (await worker.answer(openPage, preload))!;
      expect(response.status).toBe(503);
      expect(response.headers.get("Content-Type")).toBe("text/html; charset=utf-8");
      const html = await response.text();
      expect(html).toContain('<html lang="ar" dir="rtl">');
      expect(html).toContain('onclick="location.reload()">إعادة المحاولة</button>');
      expect(html).toContain('addEventListener("online", () => location.reload())');
      // No file of the site: without a connection it would be missing.
      expect(html).not.toMatch(/\s(src|href)=|url\(|@import/);
    }
  });

  it("uses the page the browser asked for while the worker was starting", async () => {
    const worker = start();
    const page = new Response("page");
    expect(await worker.answer(openPage, Promise.resolve(page))).toBe(page);
    expect(worker.fetch).not.toHaveBeenCalled();
  });

  it("asks for the page itself in browsers that do not", async () => {
    const worker = start();
    const page = new Response("page");
    worker.fetch.mockImplementation(async () => page as never);
    expect(await worker.answer(openPage)).toBe(page);
    expect(worker.fetch).toHaveBeenCalledWith(openPage);
  });

  it("leaves photos, styles, data and sent forms to the browser", async () => {
    const worker = start();
    for (const mode of ["no-cors", "cors", "same-origin"]) expect(await worker.answer({ mode, method: "GET" })).toBeUndefined();
    expect(await worker.answer({ mode: "navigate", method: "POST" })).toBeUndefined();
  });

  it("stores nothing and removes what earlier versions stored", async () => {
    const worker = start();
    await worker.activate();
    await worker.answer(openPage, Promise.resolve(new Response("page")));
    expect(worker.caches.delete).toHaveBeenCalledWith("diyarak-v3");
    expect(worker.caches.open).not.toHaveBeenCalled();
    expect(worker.self.registration.navigationPreload.enable).toHaveBeenCalled();
    expect(worker.self.clients.claim).toHaveBeenCalled();
  });
});
