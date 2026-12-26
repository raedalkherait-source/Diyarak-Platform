"use client";

import { useEffect, useLayoutEffect, useRef, type ComponentPropsWithRef } from "react";
import { repeatPress, takeEarlyPress } from "@/lib/earlyPress";

/** A button that also answers when it was pressed before the page's script arrived (ADR-0158). */
export function EarlyButton({ ref, ...props }: Omit<ComponentPropsWithRef<"button">, "type">) {
  const button = useRef<HTMLButtonElement>(null);
  const early = useRef<ReturnType<typeof takeEarlyPress>>(null);

  // Before the browser can deliver another press, which React then answers itself.
  useLayoutEffect(() => {
    if (button.current) early.current ??= takeEarlyPress(button.current);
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

  return (
    <button
      {...props}
      type="button"
      data-early=""
      ref={(element) => {
        button.current = element;
        if (typeof ref === "function") ref(element);
        else if (ref) ref.current = element;
      }}
    />
  );
}
