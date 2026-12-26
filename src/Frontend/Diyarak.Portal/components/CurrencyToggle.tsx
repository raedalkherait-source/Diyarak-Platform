"use client";

import { useEffect, useState } from "react";
import { EarlyButton } from "@/components/EarlyButton";
import type { Currency } from "@/lib/currency";
import { typedNumber } from "@/lib/typedNumber";
export { convertPrice } from "@/lib/currency";

const STORAGE_KEY = "diyarak_currency";
const RATE_KEY = "diyarak_usd_syp_rate";
const DEFAULT_RATE = 14500;

function getStoredCurrency(): Currency {
  try {
    const v = localStorage.getItem(STORAGE_KEY);
    if (v === "USD" || v === "SYP") return v;
  } catch { /* ignore */ }
  return "USD";
}

function getRate(): number {
  try {
    const v = localStorage.getItem(RATE_KEY);
    if (v) {
      const n = Number(v);
      if (n > 0 && Number.isFinite(n)) return n;
    }
  } catch { /* ignore */ }
  return DEFAULT_RATE;
}

export function CurrencyToggle() {
  const [currency, setCurrency] = useState<Currency>("USD");
  const [rate, setRate] = useState(DEFAULT_RATE);
  const [editing, setEditing] = useState(false);
  const [draft, setDraft] = useState("");

  useEffect(() => {
    setCurrency(getStoredCurrency());
    setRate(getRate());
  }, []);

  function toggle() {
    const next: Currency = currency === "USD" ? "SYP" : "USD";
    setCurrency(next);
    try { localStorage.setItem(STORAGE_KEY, next); } catch { /* ignore */ }
    window.dispatchEvent(new Event("diyarak_currency_change"));
  }

  function saveRate() {
    const n = Number(typedNumber(draft) ?? NaN);
    if (n > 0 && Number.isFinite(n)) {
      setRate(n);
      try { localStorage.setItem(RATE_KEY, String(n)); } catch { /* ignore */ }
      window.dispatchEvent(new Event("diyarak_currency_change"));
    }
    setEditing(false);
  }

  return (
    <div className="currency-toggle">
      <EarlyButton onClick={toggle} className="currency-toggle-btn" aria-label={`العملة: ${currency === "USD" ? "دولار" : "ليرة سورية"} — اضغط للتبديل`}>
        {currency === "USD" ? "$ دولار" : "ل.س ليرة"}
      </EarlyButton>
      <EarlyButton
        onClick={() => { setDraft(String(rate)); setEditing(!editing); }}
        className="currency-rate-btn"
        aria-expanded={editing}
      >
        <span className="sr-only">تعديل سعر الصرف: </span>⇄ {new Intl.NumberFormat("ar-SY-u-nu-latn").format(rate)}
      </EarlyButton>
      {editing ? (
        <div className="currency-rate-editor">
          <label>
            سعر الدولار بالليرة:
            <input
              type="text"
              inputMode="numeric"
              enterKeyHint="done"
              spellCheck={false}
              value={draft}
              onChange={(e) => setDraft(e.target.value)}
              onKeyDown={(e) => { if (e.key === "Enter") saveRate(); if (e.key === "Escape") setEditing(false); }}
              autoFocus
            />
          </label>
          <button type="button" className="button small" onClick={saveRate}>حفظ</button>
        </div>
      ) : null}
    </div>
  );
}

export function useCurrency(): { currency: Currency; rate: number } {
  const [currency, setCurrency] = useState<Currency>("USD");
  const [rate, setRate] = useState(DEFAULT_RATE);

  useEffect(() => {
    const refresh = () => {
      setCurrency(getStoredCurrency());
      setRate(getRate());
    };
    refresh();
    window.addEventListener("diyarak_currency_change", refresh);
    return () => window.removeEventListener("diyarak_currency_change", refresh);
  }, []);

  return { currency, rate };
}

