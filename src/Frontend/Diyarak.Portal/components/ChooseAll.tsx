"use client";

import { EarlyButton } from "@/components/EarlyButton";

/** Ticks every box named `name` in its form, or unticks them when all are ticked. */
export function ChooseAll({ name, children }: { name: string; children: React.ReactNode }) {
  return (
    <EarlyButton
      className="button secondary"
      onClick={(event) => {
        const boxes = [...(event.currentTarget.form?.elements ?? [])].filter(
          (element): element is HTMLInputElement => element instanceof HTMLInputElement && element.name === name,
        );
        const all = boxes.every((box) => box.checked);
        for (const box of boxes) box.checked = !all;
      }}
    >
      {children}
    </EarlyButton>
  );
}
