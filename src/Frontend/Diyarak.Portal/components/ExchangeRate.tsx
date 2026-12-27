"use client";

import { useState, useSyncExternalStore } from "react";
import { EarlyButton } from "@/components/EarlyButton";
import { convertedPrice, readRate, storedRate, storeRate, suspiciousRate, watchRate } from "@/lib/currency";
import { formatNumber } from "@/lib/format";
import type { PublicListing } from "@/lib/types";

/** The rate the visitor typed, on every page and in every tab. */
export const useExchangeRate = (): number | null => useSyncExternalStore(watchRate, storedRate, () => null);

/** Below a price: about how much it is in the other currency. Nothing until the visitor types a rate. */
export function ConvertedPrice({ price }: { price: PublicListing["price"] }) {
  const converted = convertedPrice(price, useExchangeRate());
  return converted ? <div className="price-converted">{converted}</div> : null;
}

export function ExchangeRateButton() {
  const rate = useExchangeRate();
  const [draft, setDraft] = useState<string | null>(null);
  const [error, setError] = useState("");

  function save(next: number | null) {
    if (storeRate(next)) setDraft(null);
    else setError("متصفحك لا يسمح بحفظ السعر.");
  }

  function submit() {
    const typed = readRate(draft ?? "");
    if (typed === null) setError("اكتب رقماً أكبر من صفر.");
    else save(typed);
  }

  return (
    <div className="currency-toggle">
      <EarlyButton
        onClick={() => { setDraft(draft === null ? String(rate ?? "") : null); setError(""); }}
        className="currency-rate-btn"
        aria-expanded={draft !== null}
      >
        {rate === null ? "⇄ تحويل العملة" : `⇄ الدولار = ${formatNumber(rate)} ل.س جديدة`}
      </EarlyButton>
      {rate !== null && rate >= suspiciousRate && draft === null ? (
        <span className="warning" role="status">إن كان هذا السعر بالليرة القديمة فاحذف منه صفرين، لأن أسعار الموقع بالليرة الجديدة.</span>
      ) : null}
      {draft !== null ? (
        <div className="currency-rate-editor">
          <label>
            كم ليرة جديدة سعر الدولار؟
            <input
              type="text"
              inputMode="decimal"
              enterKeyHint="done"
              maxLength={20}
              spellCheck={false}
              value={draft}
              aria-invalid={error !== ""}
              onChange={(e) => { setDraft(e.target.value); setError(""); }}
              onKeyDown={(e) => { if (e.key === "Enter") submit(); if (e.key === "Escape") setDraft(null); }}
              autoFocus
            />
          </label>
          <button type="button" className="button" onClick={submit}>حفظ</button>
          {rate !== null ? <button type="button" className="button secondary" onClick={() => save(null)}>إيقاف التحويل</button> : null}
          {error ? <span className="form-error" role="alert">{error}</span> : null}
        </div>
      ) : null}
    </div>
  );
}
