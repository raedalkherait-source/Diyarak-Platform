"use client";

import { useEffect } from "react";
import { createNavigationGuard } from "@/lib/stuckNavigation";

/** Opens the page of a pressed link when its data arrived and nothing happened (ADR-0165). */
export function NavigationGuard() {
  useEffect(() => {
    if (typeof PerformanceObserver === "undefined") return;
    const guard = createNavigationGuard(window);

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
