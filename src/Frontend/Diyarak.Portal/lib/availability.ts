import { dayFormat, isoDay } from "./projectCompletion";

const pattern = /^\d{4}-\d{2}-\d{2}$/;
const yearsAhead = 5;

/** From when a property is free, as words: «الآن» once the day has come in Damascus; empty without a date (ADR-0222). */
export function availableFromText(date: string | null, now: Date): string {
  if (!date || !pattern.test(date)) return "";
  return date <= isoDay.format(now) ? "الآن" : dayFormat.format(new Date(`${date}T00:00:00Z`));
}

/** Whether a day can be meant. One in the past may stay from before, but not a year typed only in part. */
export function isAvailabilityDate(date: string, now: Date): boolean {
  if (!pattern.test(date)) return false;
  const day = new Date(`${date}T00:00:00Z`);
  if (Number.isNaN(day.getTime()) || day.toISOString().slice(0, 10) !== date) return false;
  const last = new Date(now);
  last.setUTCFullYear(last.getUTCFullYear() + yearsAhead);
  return day.getUTCFullYear() >= 2020 && day <= last;
}
