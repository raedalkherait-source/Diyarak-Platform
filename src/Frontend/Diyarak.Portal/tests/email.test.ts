import { describe, expect, it } from "vitest";
import { meantEmail, normalizeEmail } from "@/lib/email";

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

describe("meantEmail", () => {
  it.each([
    ["gmial.com", "gmail.com"],
    ["gmai.com", "gmail.com"],
    ["gmaill.com", "gmail.com"],
    ["gmail.con", "gmail.com"],
    ["gmail.co", "gmail.com"],
    ["hotmial.com", "hotmail.com"],
    ["outlok.com", "outlook.com"],
    ["yaho.com", "yahoo.com"],
    ["iclould.com", "icloud.com"],
  ])("takes %s for %s", (typed, meant) => expect(meantEmail(`name@${typed}`)).toBe(`name@${meant}`));

  it.each(["gmail.com", "mail.com", "ymail.com", "email.com", "yahoo.fr", "hotmail.fr", "outlook.sa", "live.com", "gmx.com", "example.test", "diyarak.app"])(
    "leaves %s alone", (domain) => expect(meantEmail(`name@${domain}`)).toBeNull());
});
