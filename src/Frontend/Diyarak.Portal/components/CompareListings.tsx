"use client";

import { useEffect, useState, useCallback } from "react";
import Link from "next/link";
import { EarlyButton } from "@/components/EarlyButton";

const STORAGE_KEY = "diyarak_compare";
const MAX_COMPARE = 4;

interface CompareItem {
  id: string;
  headline: string;
  price: string;
}

export function storedForComparison(): CompareItem[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return [];
    const parsed = JSON.parse(raw);
    return Array.isArray(parsed) ? parsed.slice(0, MAX_COMPARE) : [];
  } catch {
    return [];
  }
}

function save(items: CompareItem[]) {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(items));
  } catch { /* ignore */ }
}

export function CompareToggle({ id, headline, price }: CompareItem) {
  const [active, setActive] = useState(false);
  const [full, setFull] = useState(false);

  useEffect(() => {
    // The bar at the bottom removes listings too.
    const refresh = () => {
      setActive(storedForComparison().some((item) => item.id === id));
      setFull(false);
    };
    refresh();
    window.addEventListener("diyarak_compare_change", refresh);
    return () => window.removeEventListener("diyarak_compare_change", refresh);
  }, [id]);

  function toggle() {
    const items = storedForComparison();
    const index = items.findIndex((item) => item.id === id);
    if (index >= 0) {
      items.splice(index, 1);
    } else {
      if (items.length >= MAX_COMPARE) return setFull(true);
      items.push({ id, headline, price });
    }
    save(items);
    window.dispatchEvent(new Event("diyarak_compare_change"));
  }

  return (
    <>
      <EarlyButton onClick={toggle} className="compare-toggle" aria-pressed={active}>
        {active ? "✓ في المقارنة" : "⊞ قارن"}
      </EarlyButton>
      {full ? <p className="notice compare-full" role="alert">تتسع المقارنة لأربعة إعلانات. أزل واحداً منها أولاً.</p> : null}
    </>
  );
}

export function CompareBar() {
  const [items, setItems] = useState<CompareItem[]>([]);
  const [expanded, setExpanded] = useState(false);

  const refresh = useCallback(() => setItems(storedForComparison()), []);

  useEffect(() => {
    refresh();
    window.addEventListener("diyarak_compare_change", refresh);
    return () => window.removeEventListener("diyarak_compare_change", refresh);
  }, [refresh]);

  function remove(id: string) {
    const updated = storedForComparison().filter((item) => item.id !== id);
    save(updated);
    setItems(updated);
    window.dispatchEvent(new Event("diyarak_compare_change"));
  }

  function clearAll() {
    save([]);
    setItems([]);
    window.dispatchEvent(new Event("diyarak_compare_change"));
  }

  if (items.length === 0) return null;

  return (
    <div className="compare-bar">
      <div className="container compare-bar-inner">
        <span className="desktop-only">المقارنة ({items.length} من {MAX_COMPARE})</span>
        <button type="button" className="compare-bar-toggle mobile-only" aria-expanded={expanded} aria-controls="compare-bar-items" onClick={() => setExpanded(!expanded)}>
          {expanded ? "▾" : "▴"} المقارنة ({items.length} من {MAX_COMPARE})
        </button>
        <div id="compare-bar-items" className={`compare-bar-items${expanded ? " expanded" : ""}`}>
          {items.map((item) => (
            <span key={item.id} className="compare-bar-chip">
              {item.headline.slice(0, 25)}{item.headline.length > 25 ? "…" : ""}
              <button type="button" onClick={() => remove(item.id)} aria-label={`إزالة ${item.headline}`}>×</button>
            </span>
          ))}
        </div>
        <div className="compare-bar-actions">
          {items.length >= 2 ? (
            <Link href="/compare" className="button small">عرض المقارنة</Link>
          ) : (
            <span className="notice">أضف إعلاناً آخر</span>
          )}
          <button type="button" onClick={clearAll} className="button secondary small">مسح</button>
        </div>
      </div>
    </div>
  );
}
