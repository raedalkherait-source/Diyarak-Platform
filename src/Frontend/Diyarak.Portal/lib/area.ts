import { formatNumber } from "./format";
import { typedNumber } from "./typedNumber";
import type { PublicListingArea } from "./types";

/** The factors of Area.ConvertTo in the API. */
const squareMeters: Record<string, number> = { SquareMeter: 1, SquareFoot: 0.09290304, Hectare: 10_000, Dunum: 1_000 };

/** An area in square metres; 0 when its unit is unknown. */
export const inSquareMeters = (area: PublicListingArea): number => area.value * (squareMeters[area.unit] ?? 0);

/** The largest areas the forms take. Above 100 dunums a number in square metres is most likely a mistake (ADR-0228). */
export const maximumSquareMeters = 100_000;
export const maximumDunums = 10_000;

/** What an area typed in dunums is in square metres, e.g. "= 2,500 م²"; empty when it is not a usable number. */
export function dunumsText(typed: string): string {
  const number = Number(typedNumber(typed) ?? 0);
  return number > 0 && number <= maximumDunums ? `= ${formatNumber(inSquareMeters({ value: number, unit: "Dunum" }))} م²` : "";
}
