import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import { contractorTelHref, contractorWhatsAppHref } from "@/lib/contact";

const app = join(__dirname, "..", "app");

describe("contractorWhatsAppHref", () => {
  it("links Syrian mobiles in any common spelling with a greeting", () => {
    const href = contractorWhatsAppHref("0933 123 456", "ورشة النور");
    expect(href).not.toBeNull();
    const url = new URL(href!);
    expect(url.origin + url.pathname).toBe("https://wa.me/963933123456");
    expect(url.searchParams.get("text")).toBe("مرحباً ورشة النور، وجدتك في دليل المقاولين على ديارك.");
    expect(contractorWhatsAppHref("+963933123456", "x")).toMatch(/^https:\/\/wa\.me\/963933123456\?/);
    expect(contractorWhatsAppHref("٠٩٣٣١٢٣٤٥٦", "x")).toMatch(/^https:\/\/wa\.me\/963933123456\?/);
  });

  it("returns nothing for landlines and unreadable numbers", () => {
    expect(contractorWhatsAppHref("+963112223344", "x")).toBeNull();
    expect(contractorWhatsAppHref("011 222 3344", "x")).toBeNull();
    expect(contractorWhatsAppHref("اتصل بنا", "x")).toBeNull();
  });
});

describe("contractorTelHref", () => {
  it("dials mobiles in E.164 and strips separators from anything else", () => {
    expect(contractorTelHref("0933 123 456")).toBe("tel:+963933123456");
    expect(contractorTelHref("+963 11 222 3344")).toBe("tel:+963112223344");
    expect(contractorTelHref("011-222-3344")).toBe("tel:0112223344");
  });
});

describe("contractor pages", () => {
  const list = readFileSync(join(app, "contractors", "(index)", "page.tsx"), "utf8");
  const page = readFileSync(join(app, "contractors", "[id]", "page.tsx"), "utf8");

  it("link every directory card to the contractor's page", () => {
    expect(list).toContain("href={`/contractors/${c.id}`}");
  });

  it("show reviews with the form and a canonical profile URL", () => {
    expect(page).toContain('subjectType="Contractor"');
    expect(page).toContain("path: `/contractors/${contractor.id}`");
    expect(page).toContain('"@type": "HomeAndConstructionBusiness"');
  });

  it("leave the number to those who ask for it (ADR-0329)", () => {
    for (const source of [list, page]) expect(source).not.toMatch(/phone|tel:/i);
    expect(page).toContain("<ContactButton subject={{ contractor: contractor.id }}");
  });
});
