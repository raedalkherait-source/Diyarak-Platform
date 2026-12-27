"use client";

import { useLayoutEffect } from "react";
import { forgetUnsent } from "@/lib/unsentListing";

/** On the page of a saved listing: the form for a new one starts empty again (ADR-0142). */
export function ForgetUnsentListing({ listingId }: { listingId: string }) {
  useLayoutEffect(() => forgetUnsent(listingId), [listingId]);
  return null;
}
