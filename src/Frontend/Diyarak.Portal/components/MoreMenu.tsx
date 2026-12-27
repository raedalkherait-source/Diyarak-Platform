"use client";

import { useEffect, useRef, type ReactNode } from "react";

/** A button with more places to go. It opens without the page's script; that only closes it again (ADR-0180). */
export function MoreMenu({ children }: { children: ReactNode }) {
  const ref = useRef<HTMLDetailsElement>(null);

  useEffect(() => {
    const press = (event: MouseEvent) => {
      if (ref.current && !ref.current.contains(event.target as Node)) ref.current.open = false;
    };
    const key = (event: KeyboardEvent) => {
      if (event.key !== "Escape" || !ref.current?.open) return;
      ref.current.open = false;
      ref.current.querySelector("summary")?.focus();
    };
    document.addEventListener("click", press);
    document.addEventListener("keydown", key);
    return () => {
      document.removeEventListener("click", press);
      document.removeEventListener("keydown", key);
    };
  }, []);

  return (
    <details ref={ref} className="more-menu">
      <summary className="button secondary">المزيد</summary>
      <div className="more-menu-items">{children}</div>
    </details>
  );
}
