import type { FormValues } from "./listingForm";

/** What somebody has typed in the form for a new listing, kept in the tab until it is saved (ADR-0142). */
export interface UnsentListing {
  /** The account that typed it: the next person at a shared computer must not see it. */
  owner: string;
  ids: { propertyId: string; listingId: string };
  values: FormValues;
  /** How often it was sent without an answer, and whether it still stands as it was sent (ADR-0179). */
  unanswered?: number;
  unchanged?: boolean;
}

const key = "diyarak_new_listing";
/** These have a value before anybody has typed. */
const preset = new Set(["publishingRole", "priceMode", "priceCurrency", "livingAreaUnit", "allowCalls", "allowWhatsApp", "contactPhone"]);

export function keepUnsent(unsent: Pick<UnsentListing, "owner" | "ids" | "values">, sending = false): void {
  const typed = Object.entries(unsent.values).some(([name, value]) => !preset.has(name) && value.length > 0);
  try {
    const before = JSON.parse(sessionStorage.getItem(key) ?? "null") as Partial<UnsentListing> | null;
    const same = before?.ids?.listingId === unsent.ids.listingId ? before : null;
    const unanswered = (same?.unanswered ?? 0) + (sending ? 1 : 0);
    const unchanged = sending || (same?.unchanged === true && JSON.stringify(same.values) === JSON.stringify(unsent.values));
    if (typed) sessionStorage.setItem(key, JSON.stringify({ ...unsent, unanswered, unchanged }));
    else sessionStorage.removeItem(key);
  } catch {
    // Storage can be full or switched off. The form works without it.
  }
}

/** An answer came, and it was not "saved". */
export function unsentWasAnswered(): void {
  try {
    const unsent = JSON.parse(sessionStorage.getItem(key) ?? "null") as UnsentListing | null;
    if (unsent) sessionStorage.setItem(key, JSON.stringify({ ...unsent, unanswered: 0, unchanged: false }));
  } catch {
    // As above.
  }
}

/** After two lost answers, nobody knows which of them was saved. */
export const mayBeSaved = (unsent: UnsentListing | null): boolean => unsent?.unanswered === 1 && unsent.unchanged === true;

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
