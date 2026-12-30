import { describe, expect, it } from "vitest";
import { normalizeEmail } from "@/lib/email";

describe("normalizeEmail", () => {
  it.each([
    ["name@example.com", "name@example.com"],
    [" Name.Family@Example.COM ", "name.family@example.com"],
    ["\u200ename١٢@example.com\u200f", "name12@example.com"],
    ["name+tag@mail.example.co.uk", "name+tag@mail.example.co.uk"],
  ])("reads %j", (typed, email) => expect(normalizeEmail(typed)).toBe(email));

  // The same as in the domain's tests.
  it.each(["", "name", "name@example", "name@", "@example.com", "a..b@example.com", ".a@example.com", "a@-example.com", "a@example.c", "اسم@example.com", "0912345678", "a@b.com, c@d.com",
    `${"a".repeat(65)}@example.com`, `a@${"b.".repeat(130)}com`])("refuses %j", (typed) => expect(normalizeEmail(typed)).toBeNull());
});
