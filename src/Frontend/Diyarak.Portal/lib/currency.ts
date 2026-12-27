import { formatAmount } from "./format";
import { typedNumber } from "./typedNumber";

const STORAGE_KEY = "diyarak_usd_syp_rate";
const CHANGED = "diyarak_exchange_rate_change";

interface Price {
  isOnRequest: boolean;
  amount: number | null;
  currency: string | null;
}

/** A typed exchange rate in new Syrian pounds for a dollar, or null when it is not one. */
export function readRate(typed: string): number | null {
  const rate = Number(typedNumber(typed) ?? NaN);
  return rate > 0 && Number.isFinite(rate) ? rate : null;
}

/** From here on a rate looks like one in old pounds: a dollar cost about 118 new ones when they came (ADR-0214). */
export const suspiciousRate = 1000;

/** The rate this visitor typed. The site knows none itself (ADR-0212). */
export function storedRate(): number | null {
  try {
    const rate = Number(localStorage.getItem(STORAGE_KEY));
    return rate > 0 && Number.isFinite(rate) ? rate : null;
  } catch {
    return null;
  }
}

/** Keeps the rate in this browser, or forgets it. False when the browser keeps nothing. */
export function storeRate(rate: number | null): boolean {
  try {
    if (rate === null) localStorage.removeItem(STORAGE_KEY);
    else localStorage.setItem(STORAGE_KEY, String(rate));
    window.dispatchEvent(new Event(CHANGED));
    return true;
  } catch {
    return false;
  }
}

/** Calls back when the rate changes, also in another tab. */
export function watchRate(changed: () => void): () => void {
  window.addEventListener(CHANGED, changed);
  window.addEventListener("storage", changed);
  return () => {
    window.removeEventListener(CHANGED, changed);
    window.removeEventListener("storage", changed);
  };
}

/** A price in the other currency at the visitor's rate, e.g. "≈ 14,500,000 ل.س جديدة", or null without one. */
export function convertedPrice(price: Price, rate: number | null): string | null {
  if (rate === null || price.isOnRequest || price.amount === null) return null;
  if (price.currency === "USD") return `≈ ${formatAmount(Math.round(price.amount * rate), "SYP")}`;
  if (price.currency !== "SYP") return null;
  const dollars = price.amount / rate;
  return `≈ ${formatAmount(dollars < 10 ? Math.round(dollars * 100) / 100 : Math.round(dollars), "USD")}`;
}
