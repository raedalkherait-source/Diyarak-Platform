export const dayFormat = new Intl.DateTimeFormat("ar-SY-u-nu-latn", { dateStyle: "long", timeZone: "UTC" });
/** Today's date in Damascus, written like the API's dates. */
export const isoDay = new Intl.DateTimeFormat("en-CA", { timeZone: "Asia/Damascus", year: "numeric", month: "2-digit", day: "2-digit" });

/**
 * When a project is to be handed over, as words; null without a date. No status says that a project is
 * finished, so once the day has passed the page says just that, and calls the date expected no more (ADR-0163).
 */
export function projectCompletion(date: string | null, now: Date): { name: string; day: string; passed: boolean } | null {
  if (!date || !/^\d{4}-\d{2}-\d{2}$/.test(date)) return null;
  const passed = date < isoDay.format(now);
  return { name: passed ? "موعد التسليم المعلن" : "التسليم المتوقع", day: dayFormat.format(new Date(`${date}T00:00:00Z`)), passed };
}
