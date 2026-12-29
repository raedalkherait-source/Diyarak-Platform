"use client";

import { useEffect, useState } from "react";
import { usePathname } from "next/navigation";

const readKey = "diyarak_notifications_read";
const currentKey = "diyarak_notifications";
const changed = "diyarak_notifications_change";
/** While somebody goes from page to page, the header asks again after this time at the earliest. */
export const askAgainMs = 5 * 60_000;

type Current = { account: string; at: number; ids: string[] };

export function getReadIds(): Set<string> {
  try {
    const raw = localStorage.getItem(readKey);
    return raw ? new Set(JSON.parse(raw)) : new Set();
  } catch {
    return new Set();
  }
}

export function markAllRead(ids: string[]): void {
  try {
    const current = getReadIds();
    for (const id of ids) current.add(id);
    localStorage.setItem(readKey, JSON.stringify([...current].slice(-100)));
  } catch { /* ignore */ }
  window.dispatchEvent(new Event(changed));
}

/** What the bell of this account has. Until the tab is closed, so that not every page asks. */
export function rememberNotifications(account: string, ids: string[]): void {
  try {
    sessionStorage.setItem(currentKey, JSON.stringify({ account, at: Date.now(), ids } satisfies Current));
  } catch { /* ignore */ }
  window.dispatchEvent(new Event(changed));
}

/** Another account's are not this one's. */
export function currentNotifications(account: string): Current | null {
  try {
    const current = JSON.parse(sessionStorage.getItem(currentKey) ?? "null") as Current | null;
    return current?.account === account && Array.isArray(current.ids) ? current : null;
  } catch {
    return null;
  }
}

export function unreadCount(account: string): number {
  const read = getReadIds();
  return (currentNotifications(account)?.ids ?? []).filter((id) => !read.has(id)).length;
}

// Also after a failure, and in a browser that keeps nothing.
let asked = { account: "", at: 0 };

async function ask(account: string): Promise<void> {
  const now = Date.now();
  const last = Math.max(currentNotifications(account)?.at ?? 0, asked.account === account ? asked.at : 0);
  if (now - last < askAgainMs) return;
  asked = { account, at: now };
  try {
    const response = await fetch("/api/notifications", { cache: "no-store" });
    if (response.ok) rememberNotifications(account, ((await response.json()) as { ids: string[] }).ids);
  } catch { /* The next page after a while asks again. */ }
}

/** How many notifications are new on this device. `account` is empty for a visitor. */
export function useUnreadNotifications(account: string): number {
  const [count, setCount] = useState(0);
  const pathname = usePathname();

  useEffect(() => {
    if (!account) { setCount(0); return; }
    const update = () => setCount(unreadCount(account));
    update();
    window.addEventListener(changed, update);
    // Read in another tab.
    window.addEventListener("storage", update);
    return () => {
      window.removeEventListener(changed, update);
      window.removeEventListener("storage", update);
    };
  }, [account]);

  useEffect(() => {
    // The bell itself is on this page, and says what it has.
    if (account && pathname !== "/my") void ask(account);
  }, [account, pathname]);

  return count;
}
