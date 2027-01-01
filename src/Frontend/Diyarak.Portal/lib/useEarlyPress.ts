import { useEffect, useLayoutEffect, useRef } from "react";
import { repeatPress, takeEarlyPress } from "@/lib/earlyPress";

/** For a button or a form with data-early: what was asked of it before the page's script arrived is done then. */
export function useEarlyPress<T extends HTMLElement>() {
  const element = useRef<T>(null);
  const early = useRef<ReturnType<typeof takeEarlyPress>>(null);

  // Before the browser can deliver another press, which React then answers itself.
  useLayoutEffect(() => {
    if (element.current) early.current ??= takeEarlyPress(element.current);
  }, []);

  useEffect(() => {
    const press = early.current;
    if (!press) return;
    // First the page shows what the browser remembers, such as an open note.
    const timer = setTimeout(() => {
      early.current = null;
      repeatPress(press);
    }, 50);
    return () => clearTimeout(timer);
  }, []);

  return element;
}
