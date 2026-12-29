"use client";

import { useEffect, useLayoutEffect, useRef, useState, type ReactNode } from "react";
import { readValues, type FormValues } from "@/lib/listingForm";
import { differs, forgetEdits, keepEdits, readEdits, wasSent, type EditForm } from "@/lib/unsavedEdits";

export interface EditsHelp {
  /** What the form starts with. */
  values: FormValues;
  changed: () => boolean;
  /** Call it when the form is saved. */
  onSaved: () => void;
}

/**
 * Around a form: brings back what was typed and not saved, also after signing in again (ADR-0157, ADR-0267). Then its page
 * opens at the form, if that is what the session had ended for.
 */
export function KeepEdits({ listingId, form, saved, read = readValues, isSaved, children }: {
  /** Or whatever else the form is for. When every account has the same, the account's id is part of it. */
  listingId: string;
  form: EditForm;
  saved: FormValues;
  read?: (form: FormData) => FormValues;
  /** For a form that makes something new: whether what was typed has become something already. */
  isSaved?: (values: FormValues) => boolean;
  children: (help: EditsHelp) => ReactNode;
}) {
  const box = useRef<HTMLDivElement>(null);
  const stored = useRef(saved);
  const notice = useRef<HTMLDivElement>(null);
  const done = useRef(isSaved);
  const [start, setStart] = useState<{ round: number; edits: FormValues | null }>({ round: 0, edits: null });
  // Before anything is typed: a later step could put back what was there a moment ago.
  useLayoutEffect(() => {
    const edits = readEdits(listingId, form, stored.current);
    if (edits && done.current?.(edits)) forgetEdits(listingId, form);
    else if (edits) setStart({ round: 1, edits });
  }, [listingId, form]);
  useEffect(() => {
    if (start.round !== 1 || !notice.current) return;
    for (let around = notice.current.parentElement; around; around = around.parentElement)
      if (around instanceof HTMLDetailsElement) around.open = true;
    // Whoever has scrolled already stays where they are.
    if (wasSent(listingId, form) && window.scrollY === 0) notice.current.scrollIntoView({ block: "center" });
  }, [start.round, listingId, form]);
  // The page can show what was saved without loading again. Edits of what was there before no longer fit.
  const shown = JSON.stringify(saved);
  useEffect(() => {
    const now = JSON.parse(shown) as FormValues;
    if (!differs(stored.current, now)) return;
    stored.current = now;
    forgetEdits(listingId, form);
    setStart(({ round }) => ({ round, edits: null }));
  }, [shown, listingId, form]);

  const current = () => {
    const element = box.current?.querySelector("form");
    return element ? read(new FormData(element)) : null;
  };
  const keep = (sending = false) => {
    const values = current();
    if (values) keepEdits(listingId, form, stored.current, values, sending);
  };
  const changed = () => {
    const values = current();
    return values !== null && differs(stored.current, values);
  };
  const onSaved = () => {
    const values = current();
    if (values) stored.current = Object.fromEntries(Object.keys(stored.current).map((name) => [name, values[name] ?? ""]));
    forgetEdits(listingId, form);
    setStart(({ round }) => ({ round, edits: null }));
  };
  const discard = () => {
    forgetEdits(listingId, form);
    setStart(({ round }) => ({ round: round + 1, edits: null }));
  };

  return (
    <>
      {start.edits ? (
        <div ref={notice} className="toolbar unsaved-edits" role="status">
          <span>أعدنا ما كتبته هنا ولم يُحفظ بعد.</span>
          <button type="button" className="button secondary" onClick={discard}>تجاهل ما كتبته</button>
        </div>
      ) : null}
      {/* The map and its buttons change the form without a change event. */}
      <div ref={box} key={start.round} onChange={() => keep()} onClick={() => setTimeout(keep)} onSubmit={() => keep(true)}>
        {children({ values: start.edits ?? stored.current, changed, onSaved })}
      </div>
    </>
  );
}
