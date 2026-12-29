import { beforeEach, describe, expect, it, vi } from "vitest";
import { currentNotifications, markAllRead, rememberNotifications, unreadCount } from "@/lib/unreadNotifications";

const loadNotifications = vi.fn(async () => [{ id: "a", title: "شقة", message: "", href: "/my" }]);
const getSessionToken = vi.fn(async (): Promise<string | null> => "token");
vi.mock("@/lib/loadNotifications", () => ({ loadNotifications }));
vi.mock("@/lib/session", () => ({ getSessionToken }));
const { GET } = await import("@/app/api/notifications/route");

function storage() {
  const items = new Map<string, string>();
  return { getItem: (key: string) => items.get(key) ?? null, setItem: (key: string, value: string) => void items.set(key, value) };
}

beforeEach(() => {
  vi.stubGlobal("localStorage", storage());
  vi.stubGlobal("sessionStorage", storage());
  vi.stubGlobal("window", new EventTarget());
});

describe("the mark in the header (ADR-0277)", () => {
  it("counts what is new for this account and not read on this device", () => {
    expect(unreadCount("u1")).toBe(0);
    rememberNotifications("u1", ["a", "b"]);
    expect(unreadCount("u1")).toBe(2);
    expect(unreadCount("u2")).toBe(0);
    markAllRead(["a"]);
    expect(unreadCount("u1")).toBe(1);
  });

  it("counts nothing in a browser that keeps nothing", () => {
    const refuse = () => { throw new Error("denied"); };
    vi.stubGlobal("sessionStorage", { getItem: refuse, setItem: refuse });
    rememberNotifications("u1", ["a"]);
    expect(currentNotifications("u1")).toBeNull();
    expect(unreadCount("u1")).toBe(0);
  });

  it("gets the ids alone, and nothing for a visitor or after the session has ended", async () => {
    const response = await GET();
    expect(await response.json()).toEqual({ ids: ["a"] });
    expect(response.headers.get("Cache-Control")).toBe("no-store");
    loadNotifications.mockRejectedValueOnce(new Error("NEXT_REDIRECT"));
    expect(await (await GET()).json()).toEqual({ ids: [] });
    getSessionToken.mockResolvedValueOnce(null);
    loadNotifications.mockClear();
    expect(await (await GET()).json()).toEqual({ ids: [] });
    expect(loadNotifications).not.toHaveBeenCalled();
  });
});
