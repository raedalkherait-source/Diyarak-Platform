"use client";

/** The address of a listing photo at one of the widths in next.config.mjs, for next/image (ADR-0112). */
export default function photoLoader({ src, width }: { src: string; width: number }): string {
  return `${src}?w=${width}`;
}
