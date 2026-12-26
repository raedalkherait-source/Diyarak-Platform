import type { FormValues } from "./listingForm";

/** What somebody has typed in the form for a new listing, kept in the tab until it is saved (ADR-0142). */
export interface UnsentListing {
  /** The account that typed it: the next person at a shared computer must not see it. */
  owner: string;
  ids: { propertyId: string; listingId: string };
  values: FormValues;
}

const key = "diyarak_new_listing";
/** These have a value before anybody has typed. */
const preset = new Set(["publishingRole", "priceMode", "priceCurrency", "allowCalls", "allowWhatsApp"]);

export function keepUnsent(unsent: UnsentListing): void {
  const typed = Object.entries(unsent.values).some(([name, value]) => !preset.has(name) && value.length > 0);
  try {
    if (typed) sessionStorage.setItem(key, JSON.stringify(unsent));
    else sessionStorage.removeItem(key);
  } catch {
    // Storage can be full or switched off. The form works without it.
  }
}

export function readUnsent(owner: string): UnsentListing | null {
  try {
    const unsent = JSON.parse(sessionStorage.getItem(key) ?? "null") as Partial<UnsentListing> | null;
    if (owner && unsent?.owner === owner && unsent.ids?.listingId && unsent.ids.propertyId && unsent.values) return unsent as UnsentListing;
    if (unsent) sessionStorage.removeItem(key);
  } catch {
    // Unreadable is the same as nothing.
  }
  return null;
}

/** With an id: only if it is what became that listing. */
export function forgetUnsent(listingId?: string): void {
  try {
    const unsent = JSON.parse(sessionStorage.getItem(key) ?? "null") as Partial<UnsentListing> | null;
    if (!listingId || unsent?.ids?.listingId === listingId) sessionStorage.removeItem(key);
  } catch {
    // As above.
  }
}
