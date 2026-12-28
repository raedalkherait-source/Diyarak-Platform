"use client";

import { usePathname, useSearchParams } from "next/navigation";
import { useEffect, useLayoutEffect, useRef } from "react";
import { createNavigationGuard } from "@/lib/stuckNavigation";

/** Opens the page of a pressed link when its data arrived and nothing happened (ADR-0165). */
export function NavigationGuard() {
  const current = useRef<ReturnType<typeof createNavigationGuard> | null>(null);
  const address = `${usePathname()}?${useSearchParams()}`;
  // At once with the page: a later effect can come after somebody has gone back.
  useLayoutEffect(() => current.current?.moved(), [address]);

  useEffect(() => {
    if (typeof PerformanceObserver === "undefined") return;
    const guard = createNavigationGuard(window);
    current.current = guard;

    // On the window, so after React and Next.js: they have prevented the browser's own way by now.
    const onClick = (event: MouseEvent) => {
      const link = event.target instanceof Element ? event.target.closest("a") : null;
      if (link?.href && event.defaultPrevented) guard.pressed(link.href, event.timeStamp);
    };
    const observer = new PerformanceObserver((list) => {
      for (const entry of list.getEntries()) guard.received(entry.name, entry.startTime);
    });
    // Not { type }, which fails before Chrome 77 and Safari 14, and the whole page with it (ADR-0167).
    observer.observe({ entryTypes: ["resource"] });
    window.addEventListener("click", onClick);
    return () => {
      observer.disconnect();
      window.removeEventListener("click", onClick);
    };
  }, []);

  return null;
}
