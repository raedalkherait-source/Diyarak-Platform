import { useCallback, useEffect, useRef } from "react";

/**
 * Lets the phone's way back close what covers the page, instead of leaving the page (ADR-0176). Opening adds
 * a step to the browser's history, and closing takes it back. Call the result to close; a link inside has to
 * replace that step.
 */
export function useBackCloses(open: boolean, close: () => void): () => void {
  const steppingBack = useRef(false);

  useEffect(() => {
    if (!open) return;
    steppingBack.current = false;
    window.history.pushState(null, "");
    window.addEventListener("popstate", close);
    return () => window.removeEventListener("popstate", close);
  }, [open, close]);

  // A second press before the browser has gone back would leave the page.
  return useCallback(() => {
    if (steppingBack.current) return;
    steppingBack.current = true;
    window.history.back();
  }, []);
}
