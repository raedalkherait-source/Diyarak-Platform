import type { FormValues } from "@/lib/listingForm";

/**
 * What somebody typed in a form and has not saved yet (ADR-0157, ADR-0267). It is kept in the tab, because uploading
 * photos and most buttons of a listing's page load it afresh, and because a session can end while they write.
 */

/** "edit" and "property" belong to a listing, the others to an account. */
export type EditForm = "edit" | "property" | "agency" | "contractor" | "project" | "review" | "reply";
export interface SaveResult {
  result: "saved" | "refused" | "leaving";
  /** The version of what was saved, if there was anything to save. */
  version?: number;
}

interface KeptEdits {
  /** What was saved when it was typed. Once something else is saved, the edits no longer fit. */
  saved: FormValues;
  values: FormValues;
  /** It was sent as it stands, and no answer has come. */
  sent?: boolean;
}

const key = (listingId: string, form: EditForm) => `diyarak_edits.${listingId}.${form}`;
const text = (value: string | string[] | undefined) => (Array.isArray(value) ? [...value].sort().join() : (value ?? "").trim());

/** Compares only what saved names: a form also reads fields that it does not have. */
export function differs(saved: FormValues, values: FormValues): boolean {
  return Object.keys(saved).some((name) => text(saved[name]) !== text(values[name]));
}

export function keepEdits(listingId: string, form: EditForm, saved: FormValues, values: FormValues, sending = false): void {
  try {
    const before = JSON.parse(sessionStorage.getItem(key(listingId, form)) ?? "null") as Partial<KeptEdits> | null;
    const sent = sending || (before?.sent === true && JSON.stringify(before.values) === JSON.stringify(values));
    if (differs(saved, values)) sessionStorage.setItem(key(listingId, form), JSON.stringify({ saved, values, sent } satisfies KeptEdits));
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

/** Whether the form was sent and nothing came back but another page, such as the one to sign in again. */
export function wasSent(listingId: string, form: EditForm): boolean {
  try {
    return (JSON.parse(sessionStorage.getItem(key(listingId, form)) ?? "null") as Partial<KeptEdits> | null)?.sent === true;
  } catch {
    return false;
  }
}

/** The fields of any form, by name. */
export function readFields(form: FormData): FormValues {
  return Object.fromEntries([...form].filter((entry): entry is [string, string] => typeof entry[1] === "string" && !entry[0].startsWith("$")));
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
