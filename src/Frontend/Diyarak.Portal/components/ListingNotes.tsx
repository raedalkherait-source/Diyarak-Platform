"use client";

import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import { EarlyButton } from "@/components/EarlyButton";

const STORAGE_KEY = "diyarak_notes";

interface NotesMap {
  [listingId: string]: string;
}

function loadAll(): NotesMap {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    return raw ? JSON.parse(raw) : {};
  } catch {
    return {};
  }
}

function saveAll(notes: NotesMap) {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(notes));
  } catch { /* ignore */ }
}

export function ListingNotes({ listingId }: { listingId: string }) {
  const [note, setNote] = useState("");
  const [saved, setSaved] = useState(false);
  const [open, setOpen] = useState(false);
  const timerRef = useRef<ReturnType<typeof setTimeout>>(undefined);

  useEffect(() => () => clearTimeout(timerRef.current), []);

  // Before anything is typed: a later step could put back what was there a moment ago.
  useLayoutEffect(() => {
    const all = loadAll();
    const existing = all[listingId] ?? "";
    setNote(existing);
    if (existing) setOpen(true);
  }, [listingId]);

  const flashSaved = useCallback(() => {
    clearTimeout(timerRef.current);
    setSaved(true);
    timerRef.current = setTimeout(() => setSaved(false), 2000);
  }, []);

  function save() {
    const all = loadAll();
    if (note.trim()) {
      all[listingId] = note.trim();
    } else {
      delete all[listingId];
    }
    saveAll(all);
    flashSaved();
  }

  function remove() {
    const all = loadAll();
    delete all[listingId];
    saveAll(all);
    setNote("");
    flashSaved();
  }

  return (
    <section className="panel listing-notes">
      <EarlyButton className="notes-toggle" onClick={() => setOpen(!open)} aria-expanded={open}>
        {open ? "▾" : "▸"} ملاحظاتي الخاصة
        {!open && note ? <span className="notes-indicator" role="img" aria-label="يوجد ملاحظات محفوظة">●</span> : null}
      </EarlyButton>
      {open ? (
        <div className="notes-body">
          <textarea
            value={note}
            onChange={(e) => { setNote(e.target.value); setSaved(false); }}
            placeholder="اكتب ملاحظاتك حول هذا الإعلان (لن تُشارك مع أحد)..."
            rows={3}
            maxLength={1000}
          />
          <div className="notes-actions">
            <button type="button" className="button" onClick={save}>حفظ</button>
            {note ? <button type="button" className="button secondary" onClick={remove}>حذف</button> : null}
            {saved ? <span className="success" role="status">تم الحفظ</span> : null}
          </div>
        </div>
      ) : null}
    </section>
  );
}
