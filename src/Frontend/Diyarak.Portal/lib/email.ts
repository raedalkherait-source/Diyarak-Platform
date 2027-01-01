import { toWesternDigits } from "./phone";

// As in the domain's EmailAddress.
const pattern = /^[a-z0-9!#$%&'*+/=?^_`{|}~-]+(\.[a-z0-9!#$%&'*+/=?^_`{|}~-]+)*@([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])$/;

export const emailInvalid = "أدخل بريداً إلكترونياً صحيحاً، مثال: name@example.com";

/** An address the way the API keeps it, or null. Arabic digits and the marks that keyboards and messages add are fine. */
export function normalizeEmail(input: string): string | null {
  const email = toWesternDigits(input)
    .replace(/[\s\u061c\u200b\u200e\u200f\u202a-\u202e\u2066-\u2069]/g, "")
    .toLowerCase();
  return email.length <= 254 && email.indexOf("@") <= 64 && pattern.test(email) ? email : null;
}

const commonDomains = ["gmail.com", "hotmail.com", "outlook.com", "yahoo.com", "icloud.com"];
/** Real mail services that differ from a common one by a single letter. */
const similarDomains = ["mail.com", "email.com", "ymail.com"];

/** Whether one letter too many, too few or wrong, or two that changed places, is all that differs. */
function oneSlipApart(a: string, b: string): boolean {
  if (a === b) return false;
  let start = 0;
  while (start < a.length && a[start] === b[start]) start++;
  const [restA, restB] = [a.slice(start), b.slice(start)];
  return (
    restA.slice(1) === restB ||
    restA === restB.slice(1) ||
    restA.slice(1) === restB.slice(1) ||
    (restA.length > 1 && restA[0] === restB[1] && restA[1] === restB[0] && restA.slice(2) === restB.slice(2))
  );
}

/** The address that was probably meant, such as name@gmail.com for name@gmial.com, or null (ADR-0301). */
export function meantEmail(email: string): string | null {
  const at = email.lastIndexOf("@") + 1;
  const domain = email.slice(at);
  if (commonDomains.includes(domain) || similarDomains.includes(domain)) return null;
  const meant = commonDomains.find((common) => oneSlipApart(domain, common));
  return meant ? email.slice(0, at) + meant : null;
}

/**
 * The address to send a code to, or the one to ask about first. A form asks with two more buttons: "meant" takes the
 * suggestion for what is in the field by then, and "typed" takes the field as it is.
 */
export function emailToUse(email: string, answer: FormDataEntryValue | null): { email: string } | { suggestion: string } {
  const suggestion = answer === "typed" ? null : meantEmail(email);
  if (!suggestion) return { email };
  return answer === "meant" ? { email: suggestion } : { suggestion };
}
