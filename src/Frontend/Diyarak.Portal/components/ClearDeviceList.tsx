"use client";

import { useEffect, useRef } from "react";
import { clearDeviceList } from "@/lib/deviceList";

/** Erases a list that this browser keeps. Phones are lent, and computers shared (ADR-0245). */
export function ClearDeviceList({ storageKey, label, onCleared }: { storageKey: string; label: string; onCleared: () => void }) {
  return (
    <button type="button" className="clear-list" aria-label={label} onClick={() => { clearDeviceList(storageKey); onCleared(); }}>
      مسح
    </button>
  );
}

/** In place of the list, so that the focus is not lost with the button that was pressed. */
export function DeviceListCleared({ children }: { children: string }) {
  const ref = useRef<HTMLParagraphElement>(null);
  useEffect(() => ref.current?.focus({ preventScroll: true }), []);
  return <p ref={ref} role="status" tabIndex={-1} className="list-cleared">{children}</p>;
}
