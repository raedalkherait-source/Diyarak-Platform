"use client";

import type { ComponentPropsWithRef } from "react";
import { useEarlyPress } from "@/lib/useEarlyPress";

/** A button that also answers when it was pressed before the page's script arrived (ADR-0158). */
export function EarlyButton({ ref, ...props }: Omit<ComponentPropsWithRef<"button">, "type">) {
  const button = useEarlyPress<HTMLButtonElement>();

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
