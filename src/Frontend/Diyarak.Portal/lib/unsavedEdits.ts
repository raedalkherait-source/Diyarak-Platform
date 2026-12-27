import type { FormValues } from "@/lib/listingForm";

/**
 * What an owner changed in a form of the listing page and has not saved yet (ADR-0157). It is kept in the
 * tab, because uploading photos and most buttons of that page load it afresh.
 */

export type EditForm = "edit" | "property";
export interface SaveResult {
  result: "saved" | "refused" | "leaving";
  /** The version of what was saved, if there was anything to save. */
  version?: number;
}

interface KeptEdits {
  /** What was saved when it was typed. Once something else is saved, the edits no longer fit. */
  saved: FormValues;
  values: FormValues;
}

const key = (listingId: string, form: EditForm) => `diyarak_edits.${listingId}.${form}`;
const text = (value: string | string[] | undefined) => (Array.isArray(value) ? [...value].sort().join() : (value ?? "").trim());

/** Compares only what saved names: a form also reads fields that it does not have. */
export function differs(saved: FormValues, values: FormValues): boolean {
  return Object.keys(saved).some((name) => text(saved[name]) !== text(values[name]));
}

export function keepEdits(listingId: string, form: EditForm, saved: FormValues, values: FormValues): void {
  try {
    if (differs(saved, values)) sessionStorage.setItem(key(listingId, form), JSON.stringify({ saved, values } satisfies KeptEdits));
    else sessionStorage.removeItem(key(listingId, form));
  } catch {
    // Storage can be full or switched off. The form works without it.
  }
}

export function readEdits(listingId: string, form: EditForm, saved: FormValues): FormValues | null {
  try {
    const kept = JSON.parse(sessionStorage.getItem(key(listingId, form)) ?? "null") as Partial<KeptEdits> | null;
    if (kept?.saved && kept.values && !differs(saved, kept.saved) && differs(saved, kept.values)) return kept.values;
    if (kept) sessionStorage.removeItem(key(listingId, form));
  } catch {
    // Unreadable is the same as nothing.
  }
  return null;
}

export function forgetEdits(listingId: string, form: EditForm): void {
  try {
    sessionStorage.removeItem(key(listingId, form));
  } catch {
    // As above.
  }
}

const savers = new Map<string, () => Promise<SaveResult>>();

/** Lets the publish button save this form first. Returns how to take it back. */
export function offerSave(listingId: string, form: EditForm, save: () => Promise<SaveResult>): () => void {
  savers.set(key(listingId, form), save);
  return () => {
    if (savers.get(key(listingId, form)) === save) savers.delete(key(listingId, form));
  };
}

/** Saves what is typed in this form, if anything. */
export async function saveEdits(listingId: string, form: EditForm): Promise<SaveResult> {
  return (await savers.get(key(listingId, form))?.()) ?? { result: "saved" };
}
