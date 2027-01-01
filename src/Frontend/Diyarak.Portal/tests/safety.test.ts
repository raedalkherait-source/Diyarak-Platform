import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { renderToStaticMarkup } from "react-dom/server";
import { createElement } from "react";
import { afterEach, describe, expect, it, vi } from "vitest";
import SafetyPage from "@/app/safety/page";
import { hasMoved, rememberOwnMove } from "@/lib/ownMove";
import { ContactButton } from "@/components/ContactButton";
import { SafetyAdvice } from "@/components/SafetyAdvice";
import { contractorReportReasonLabels, reportReasonLabels } from "@/lib/moderation";

const portalFile = (path: string) => readFileSync(fileURLToPath(new URL(`../${path}`, import.meta.url)), "utf8");

describe("advice before money changes hands (ADR-0312)", () => {
  it("is beside the number before it is asked for, so that nothing moves", () => {
    const listing = renderToStaticMarkup(createElement(ContactButton, { subject: { listing: "l1" }, headline: "شقة" }));
    expect(listing).toContain("قبل أن تدفع أي مبلغ، ولو عربوناً");
    expect(listing).toContain('href="/safety"');
    expect(renderToStaticMarkup(createElement(ContactButton, { subject: { project: "p1" }, headline: "أبراج" }))).toContain("رخصة البناء");
    expect(renderToStaticMarkup(createElement(SafetyAdvice, { about: "contractor" }))).toContain("لا تدفع المبلغ كله مقدماً");
    expect(portalFile("app/contractors/[id]/page.tsx")).toContain('<SafetyAdvice about="contractor" />');
  });

  it("names the report as the visitor finds it", () => {
    const page = renderToStaticMarkup(createElement(SafetyPage));
    expect(page).toContain(`«${reportReasonLabels.FraudOrScam}»`);
    expect(contractorReportReasonLabels).toHaveProperty("FraudOrScam");
    expect(portalFile("components/ReportListing.tsx")).toContain("الإبلاغ عن هذا الإعلان");
    expect(page).toContain("«الإبلاغ عن هذا الإعلان»");
  });

  it("is found from the footer, the terms and the sitemap", () => {
    expect(portalFile("app/layout.tsx")).toContain('<NavLink href="/safety">نصائح الأمان</NavLink>');
    expect(portalFile("app/terms/page.tsx")).toContain('href="/safety"');
    expect(portalFile("app/sitemap.ts")).toContain("${base}/safety");
  });
});

describe("a move of the visitor (ADR-0312)", () => {
  afterEach(() => vi.unstubAllGlobals());

  it("counts on the page where it was made, not on the next one", () => {
    const heard: Record<string, () => void> = {};
    const location = { pathname: "/login" };
    vi.stubGlobal("window", { location });
    vi.stubGlobal("location", location);
    vi.stubGlobal("addEventListener", (kind: string, listener: () => void) => (heard[kind] = listener));
    new Function(rememberOwnMove)();
    expect(hasMoved()).toBe(false);
    heard.pointerdown!();
    expect(hasMoved()).toBe(true);
    location.pathname = "/contractors/c1";
    expect(hasMoved()).toBe(false);
    heard.wheel!();
    expect(hasMoved()).toBe(true);
  });
});
