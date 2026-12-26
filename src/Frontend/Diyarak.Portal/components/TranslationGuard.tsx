"use client";

import { useEffect } from "react";
import { followTranslation } from "@/lib/translatedText";

/** Keeps the page working while the browser shows it in another language (ADR-0166). */
export function TranslationGuard() {
  useEffect(followTranslation, []);
  return null;
}
