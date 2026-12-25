import { toWesternDigits } from "./phone";

const grouped = /^([1-9]\d{0,2})([ ,.'])(\d{3}(?:\2\d{3})*)(?:(?!\2)[,.:](\d+))?$/;
const plain = /^(\d+)(?:[,.:](\d+))?$/;

/**
 * Reads a number the way people type it (ADR-0127): Arabic or Western digits, thousands separated
 * by commas, dots or spaces, and a comma or a dot before decimals. A separator before exactly three
 * digits separates thousands, so 50.000 is fifty thousand and 120.5 is not. Returns it in the form
 * Number() reads, or null when it is not a number.
 */
export function typedNumber(input: string): string | null {
  const text = toWesternDigits(input)
    // Marks that keyboards add to keep the direction of the text.
    .replace(/[\u061c\u200e\u200f]/g, "")
    .trim()
    .replace(/\s+/g, " ")
    .replace(/[٬،]/g, ",")
    // The Arabic decimal separator never separates thousands.
    .replace("٫", ":");
  const negative = /^[-−]/.test(text);
  const digits = negative ? text.slice(1).trim() : text;

  let whole: string;
  let decimals: string | undefined;
  const groups = grouped.exec(digits);
  if (groups) {
    whole = groups[1]! + groups[3]!.replace(/\D/g, "");
    decimals = groups[4];
  } else {
    const number = plain.exec(digits);
    if (!number) return null;
    whole = number[1]!.replace(/^0+(?=\d)/, "");
    decimals = number[2];
  }

  return `${negative ? "-" : ""}${whole}${decimals ? `.${decimals}` : ""}`;
}
