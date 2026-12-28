/**
 * Now and then a pressed link does nothing: the data of the next page arrives, but the page is not
 * changed. It happened to about one press in 400 on a busy computer, inside Next.js or React, and a
 * second press works. This opens such a page the plain way (ADR-0165).
 */

/** How long a page may take to appear once its data is there. Only the slowest phones come near it. */
export const appearsWithinMs = 3000;

/** The part of the window that is used here. */
export interface NavigationWindow {
  location: { href: string; assign(url: string): void };
  setTimeout(handler: () => void, ms: number): unknown;
}

interface Press {
  from: string;
  to: string;
  time: number;
}

/** The address without the parameter that Next.js adds to its own requests, and without the place on the page. */
function plainAddress(address: string): string {
  const url = new URL(address);
  // Not with searchParams, which would write the other parameters differently.
  const query = url.search.slice(1).split("&").filter((part) => part && !part.startsWith("_rsc=")).join("&");
  return `${url.origin}${url.pathname}${query ? `?${query}` : ""}`;
}

/** Whether a pressed link leads to another page of this site, not only to a place on this page. */
export function leadsToAnotherPage(from: string, href: string): boolean {
  return new URL(href).origin === new URL(from).origin && plainAddress(href) !== plainAddress(from);
}

export function createNavigationGuard(window: NavigationWindow) {
  let press: Press | null = null;

  return {
    /**
     * A link was pressed, and the page itself takes care of it instead of the browser. The time is that
     * of the press: Next.js 16 asks for the page before this is called (ADR-0170).
     */
    pressed(href: string, time: number): void {
      const from = window.location.href;
      press = leadsToAnotherPage(from, href) ? { from, to: href, time } : null;
    },

    /** Another page is shown. The press has worked then, also when somebody is soon back where they pressed (ADR-0251). */
    moved(): void {
      if (press && window.location.href !== press.from) press = null;
    },

    /** The page has received something. */
    received(address: string, startTime: number): void {
      const waiting = press;
      if (!waiting || startTime < waiting.time || !address.includes("_rsc=") || plainAddress(address) !== plainAddress(waiting.to)) return;
      window.setTimeout(() => {
        if (press !== waiting) return;
        press = null;
        if (window.location.href === waiting.from) window.location.assign(waiting.to);
      }, appearsWithinMs);
    },
  };
}
