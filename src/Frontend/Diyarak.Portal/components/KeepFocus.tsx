"use client";

import { useEffect } from "react";
import { watchFocus } from "@/lib/keepFocus";

/** Once per page, in the layout: see lib/keepFocus.ts. */
export function KeepFocus() {
  useEffect(watchFocus, []);
  return null;
}
