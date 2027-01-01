import { readdirSync, readFileSync, statSync } from "node:fs";
import { join, relative } from "node:path";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const next = vi.hoisted(() => ({ revalidateTag: vi.fn(), visitor: "203.0.113.7" }));
vi.mock("server-only", () => ({}));
vi.mock("next/cache", () => ({ revalidateTag: next.revalidateTag }));
vi.mock("next/headers", () => ({ headers: async () => new Headers({ "x-forwarded-for": next.visitor }) }));

const { maximumKeptCharacters, publicAnswer, publicAnswerLifetimeMs, refreshPublicPages } = await import("@/lib/publicCache");
const { ApiUnavailableError, getListing, searchListings } = await import("@/lib/api");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const fetchMock = vi.fn<typeof fetch>();
let clock = 0;

beforeEach(() => {
  refreshPublicPages();
  next.revalidateTag.mockReset();
  next.visitor = "203.0.113.7";
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
  vi.spyOn(performance, "now").mockImplementation(() => clock);
  vi.spyOn(console, "error").mockImplementation(() => {});
});

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

describe("kept public answers", () => {
  it("are read once for everybody, and again after 30 seconds", async () => {
    const read = vi.fn(async () => "first");
    expect(await publicAnswer("/a", read)).toBe("first");
    clock += publicAnswerLifetimeMs - 1;
    expect(await publicAnswer("/a", read)).toBe("first");
    expect(read).toHaveBeenCalledTimes(1);

    clock += 1;
    read.mockResolvedValue("second");
    expect(await publicAnswer("/a", read)).toBe("second");
  });

  // Next's fetch cache kept showing a sold listing, because it never replaced the old answer by a 404.
  it("give way to a 404 as soon as they expire", async () => {
    await publicAnswer("/listing", async () => "for sale");
    clock += publicAnswerLifetimeMs;
    expect(await publicAnswer("/listing", async () => null)).toBeNull();
    expect(await publicAnswer("/listing", async () => "unused")).toBeNull();
  });

  it("are not shown past their time when the API fails, and the failure is not kept", async () => {
    await publicAnswer("/a", async () => "old");
    clock += publicAnswerLifetimeMs;
    await expect(publicAnswer("/a", () => Promise.reject(new Error("down")))).rejects.toThrow("down");
    expect(await publicAnswer("/a", async () => "back")).toBe("back");
  });

  it("count their age from when the API was asked", async () => {
    await publicAnswer("/slow", async () => {
      clock += 5_000;
      return "slow";
    });
    clock += publicAnswerLifetimeMs - 5_000;
    expect(await publicAnswer("/slow", async () => "new")).toBe("new");
  });

  it("are all dropped after a change, with any answer that was on its way", async () => {
    await publicAnswer("/a", async () => "before");
    let answer = (_body: string) => {};
    const onItsWay = publicAnswer("/b", () => new Promise((resolve) => (answer = resolve)));
    refreshPublicPages();
    answer("before");
    expect(await onItsWay).toBe("before");

    expect(await publicAnswer("/a", async () => "after")).toBe("after");
    expect(await publicAnswer("/b", async () => "after")).toBe("after");
    expect(next.revalidateTag).toHaveBeenCalledWith("public-pages", { expire: 0 });
  });

  it("stay within the size limit by dropping the oldest", async () => {
    const third = "x".repeat(maximumKeptCharacters / 3);
    for (const path of ["/1", "/2", "/3"]) await publicAnswer(path, async () => third);

    const again = vi.fn(async () => "read again");
    expect(await publicAnswer("/2", again)).toBe(third);
    expect(await publicAnswer("/3", again)).toBe(third);
    expect(again).not.toHaveBeenCalled();
    expect(await publicAnswer("/1", again)).toBe("read again");
  });
});

describe("public API client", () => {
  it("forwards the visitor address and leaves Next's fetch cache out", async () => {
    fetchMock.mockResolvedValue(Response.json({ listingId: id }));
    await getListing(id);

    const init = fetchMock.mock.calls[0]?.[1] as RequestInit & { next?: unknown };
    expect((init.headers as Record<string, string>)["X-Forwarded-For"]).toBe("203.0.113.7");
    expect(init.cache).toBe("no-store");
    expect(init.next).toBeUndefined();
  });

  it("asks once for visitors at different addresses, and gives each its own copy", async () => {
    fetchMock.mockResolvedValue(Response.json({ listingId: id, headline: "شقة" }));
    const first = await getListing(id);
    first!.headline = "changed by a page";
    next.visitor = "198.51.100.4";

    expect((await getListing(id))?.headline).toBe("شقة");
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it("keeps one visitor's rate limit from reaching the next", async () => {
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 429 }));
    await expect(searchListings(new URLSearchParams())).rejects.toBeInstanceOf(ApiUnavailableError);

    fetchMock.mockResolvedValueOnce(Response.json({ items: [], hasMore: false }));
    expect(await searchListings(new URLSearchParams())).toEqual({ items: [], hasMore: false });
  });

  it("shows a listing no more once the API answers 404", async () => {
    fetchMock.mockResolvedValueOnce(Response.json({ listingId: id }));
    expect(await getListing(id)).not.toBeNull();

    clock += publicAnswerLifetimeMs;
    fetchMock.mockResolvedValueOnce(Response.json({ code: "market.listing.not_found" }, { status: 404 }));
    expect(await getListing(id)).toBeNull();
  });
});

// The answers are not in Next's caches, so nothing but refreshPublicPages reaches them.
describe("changes that public pages show", () => {
  const portal = join(__dirname, "..");
  const sources = ["app", "components", "lib"].flatMap((directory) => files(join(portal, directory)));

  function files(directory: string): string[] {
    return readdirSync(directory).flatMap((name) => {
      const path = join(directory, name);
      if (statSync(path).isDirectory()) return files(path);
      return /\.tsx?$/.test(name) ? [path] : [];
    });
  }

  function usersOf(pattern: RegExp): string[] {
    return sources.filter((path) => pattern.test(readFileSync(path, "utf8"))).map((path) => relative(portal, path));
  }

  it("go through refreshPublicPages, not through Next's tags and paths", () => {
    expect(usersOf(/revalidateTag\(/)).toEqual([join("lib", "publicCache.ts")]);
    expect(usersOf(/revalidatePath\(["'`]\/(?!my\b|admin\b)/)).toEqual([]);
    expect(usersOf(/next: \{ ?(revalidate|tags)/)).toEqual([]);
  });

  it("refresh them from every file that changes listings, agencies, projects, contractors or reviews", () => {
    expect(usersOf(/refreshPublicPages\(\);/).sort()).toEqual(
      [
        "app/admin/actions.ts",
        "app/admin/publishers/actions.ts",
        "app/my/actions.ts",
        "app/my/listings/[id]/status/route.ts",
        "app/my/listings/bulk/route.ts",
        "lib/ownerListingForms.ts",
        "lib/photoButtons.ts",
      ].map((path) => join(...path.split("/"))),
    );
  });
});
