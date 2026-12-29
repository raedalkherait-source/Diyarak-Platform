"use client";

import { EarlyButton } from "@/components/EarlyButton";

export function PrintButton() {
  return <EarlyButton className="button" onClick={() => window.print()}>اطبع الورقة</EarlyButton>;
}
