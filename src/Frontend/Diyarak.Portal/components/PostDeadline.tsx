"use client";

import { withPostDeadline } from "@/lib/postDeadline";

// With the page's scripts and not in an effect: Next.js sends its server actions with window.fetch too.
if (typeof window !== "undefined") window.fetch = withPostDeadline(window.fetch.bind(window));

/** Ends posts that nobody answers (ADR-0248). */
export function PostDeadline() {
  return null;
}
