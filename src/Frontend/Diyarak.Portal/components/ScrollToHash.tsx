"use client";

import { useEffect } from "react";
import { hasMoved } from "@/lib/ownMove";

/**
 * Brings the section with this id into view and focus when the address points at it, as after the
 * photo buttons (ADR-0099). The browser cannot do it on its own here: the page streams in behind
 * its loading state, so the section is not there yet when the browser looks for it. Whoever has moved on
 * already stays where they are (ADR-0186).
 */
export function ScrollToHash({ id }: { id: string }) {
  useEffect(() => {
    if (window.location.hash !== `#${id}` || hasMoved()) return;
    const target = document.getElementById(id);
    target?.scrollIntoView({ block: "start" });
    target?.focus({ preventScroll: true });
  }, [id]);
  return null;
}
