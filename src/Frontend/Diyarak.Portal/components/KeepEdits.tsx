"use client";

import { useLayoutEffect, useRef, useState, type ReactNode } from "react";
import { readValues, type FormValues } from "@/lib/listingForm";
import { differs, forgetEdits, keepEdits, readEdits, type EditForm } from "@/lib/unsavedEdits";

export interface EditsHelp {
  /** What the form starts with. */
  values: FormValues;
  changed: () => boolean;
  /** Call it when the form is saved. */
  onSaved: () => void;
}

/** Around a form of the owner's listing page: brings back what was typed and not saved (ADR-0157). */
export function KeepEdits({ listingId, form, saved, children }: {
  listingId: string;
  form: EditForm;
  saved: FormValues;
  children: (help: EditsHelp) => ReactNode;
}) {
  const box = useRef<HTMLDivElement>(null);
  const stored = useRef(saved);
  const [start, setStart] = useState<{ round: number; edits: FormValues | null }>({ round: 0, edits: null });
  // Before anything is typed: a later step could put back what was there a moment ago.
  useLayoutEffect(() => {
    const edits = readEdits(listingId, form, stored.current);
    if (edits) setStart({ round: 1, edits });
  }, [listingId, form]);

  const current = () => {
    const element = box.current?.querySelector("form");
    return element ? readValues(new FormData(element)) : null;
  };
  const keep = () => {
    const values = current();
    if (values) keepEdits(listingId, form, stored.current, values);
  };
  const changed = () => {
    const values = current();
    return values !== null && differs(stored.current, values);
  };
  const onSaved = () => {
    const values = current();
    if (values) stored.current = Object.fromEntries(Object.keys(stored.current).map((name) => [name, values[name] ?? ""]));
    forgetEdits(listingId, form);
  };
  const discard = () => {
    forgetEdits(listingId, form);
    setStart(({ round }) => ({ round: round + 1, edits: null }));
  };

  return (
    <>
      {start.edits ? (
        <div className="toolbar unsaved-edits" role="status">
          <span>أعدنا ما كتبته هنا ولم يُحفظ بعد.</span>
          <button type="button" className="button secondary" onClick={discard}>تجاهل ما كتبته</button>
        </div>
      ) : null}
      {/* The map and its buttons change the form without a change event. */}
      <div ref={box} key={start.round} onChange={keep} onClick={() => setTimeout(keep)}>
        {children({ values: start.edits ?? stored.current, changed, onSaved })}
      </div>
    </>
  );
}
