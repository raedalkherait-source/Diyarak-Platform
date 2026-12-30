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
