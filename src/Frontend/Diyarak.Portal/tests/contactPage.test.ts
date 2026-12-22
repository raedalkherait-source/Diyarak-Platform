import { readdirSync, readFileSync, statSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { normalizePhone } from "@/lib/phone";
import { supportWhatsAppDisplay, supportWhatsAppHref, supportWhatsAppNumber } from "@/lib/site";

const portal = join(__dirname, "..");

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return sourceFiles(path);
    return /\.(ts|tsx)$/.test(name) ? [path] : [];
  });
}

describe("support WhatsApp", () => {
  it("is a valid E.164 number shown with the same digits", () => {
    expect(normalizePhone(supportWhatsAppNumber)).toBe(supportWhatsAppNumber);
    expect(supportWhatsAppDisplay.replace(/\s/g, "")).toBe(supportWhatsAppNumber);
  });

  it("opens a chat with the support number and an Arabic greeting", () => {
    const url = new URL(supportWhatsAppHref());
    expect(url.origin + url.pathname).toBe(`https://wa.me/${supportWhatsAppNumber.slice(1)}`);
    expect(url.searchParams.get("text")).toBe("مرحباً فريق ديارك،");
  });

  it("is what the contact page links to", () => {
    const page = readFileSync(join(portal, "app", "contact", "page.tsx"), "utf8");
    expect(page).toContain("href={supportWhatsAppHref()}");
    expect(page).toContain("{supportWhatsAppDisplay}");
  });

  it("leaves no placeholder wa.me links anywhere in the portal", () => {
    const files = [...sourceFiles(join(portal, "app")), ...sourceFiles(join(portal, "components")), ...sourceFiles(join(portal, "lib"))];
    for (const file of files) {
      // A wa.me link must be followed by a number, a template value or the share query, never a word.
      for (const match of readFileSync(file, "utf8").matchAll(/https:\/\/wa\.me\/([^"'`\s]*)/g)) {
        expect(match[1], file).toMatch(/^(\d|\$\{|\?)/);
      }
    }
  });
});
