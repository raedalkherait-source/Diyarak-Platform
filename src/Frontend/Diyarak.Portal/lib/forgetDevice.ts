/** Settings of the browser that say nothing about a person. */
const kept = new Set(["diyarak_theme", "diyarak_usd_syp_rate"]);

/** Erases what this browser keeps of a person: notes, last searches, listings opened, what was typed (ADR-0261). */
export function forgetDevice(): void {
  for (const storage of ["localStorage", "sessionStorage"] as const) {
    try {
      for (const key of Object.keys(window[storage])) if (key.startsWith("diyarak") && !kept.has(key)) window[storage].removeItem(key);
    } catch {
      // Without storage nothing is kept.
    }
  }
}
