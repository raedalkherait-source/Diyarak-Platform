import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { answerLinks, supportTopicLabels } from "../lib/supportMessages";

describe("messages from the contact page", () => {
  it("names every topic that the API knows", () => {
    const source = readFileSync("../../Application/Diyarak.Market.Application/SupportMessages/SupportMessages.cs", "utf8");
    const topics = [...(/enum SupportTopic\s*\{([^}]*)\}/.exec(source)?.[1] ?? "").matchAll(/(\w+) = \d/g)].map((match) => match[1]);
    expect(Object.keys(supportTopicLabels)).toEqual(topics);
  });

  it("offers a way to answer a phone number or an email address", () => {
    expect(answerLinks("٠٩١٢ ٣٤٥ ٦٧٨").map((link) => link.href)).toEqual(["https://wa.me/963912345678", "tel:+963912345678"]);
    expect(answerLinks("samer@example.com").map((link) => link.href)).toEqual(["mailto:samer@example.com"]);
  });

  it("makes no link of anything else", () => {
    for (const contact of ["سامر", "a@example.com?bcc=b@example.com", "a@example.com,b@example.com", "javascript:alert(1)", "https://example.com/@a"]) {
      expect(answerLinks(contact)).toEqual([]);
    }
  });

  it("sends to the site itself, because the page's security policy refuses a form to a mail address", () => {
    for (const file of ["app/contact/page.tsx", "components/ContactForm.tsx"]) expect(readFileSync(file, "utf8")).not.toMatch(/action="mailto/);
  });
});
