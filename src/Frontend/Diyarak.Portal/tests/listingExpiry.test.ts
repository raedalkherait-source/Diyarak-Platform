import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { confirmReminderDays, isExpired, needsConfirmationSoon } from "@/lib/listingExpiry";

const now = new Date("2026-12-25T09:00:00Z");
const inDays = (days: number) => new Date(now.getTime() + days * 86_400_000).toISOString();

describe("listing expiry reminders (ADR-0110)", () => {
  it("reminds the owner of a published listing a week before its time to confirm by", () => {
    expect(confirmReminderDays).toBe(7);
    expect(needsConfirmationSoon({ status: "Published", confirmBy: inDays(7) }, now)).toBe(true);
    expect(needsConfirmationSoon({ status: "Published", confirmBy: inDays(-1) }, now)).toBe(true);
    expect(needsConfirmationSoon({ status: "Published", confirmBy: inDays(8) }, now)).toBe(false);
  });

  it("does not remind while expiry is off, for other statuses, or for an unreadable time", () => {
    expect(needsConfirmationSoon({ status: "Published", confirmBy: null }, now)).toBe(false);
    expect(needsConfirmationSoon({ status: "Paused", confirmBy: inDays(1) }, now)).toBe(false);
    expect(needsConfirmationSoon({ status: "Published", confirmBy: "soon" }, now)).toBe(false);
  });

  it("tells an expired listing from one its owner paused", () => {
    expect(isExpired({ status: "Paused", expiredAt: inDays(-2) })).toBe(true);
    expect(isExpired({ status: "Paused", expiredAt: null })).toBe(false);
    expect(isExpired({ status: "Published", expiredAt: null })).toBe(false);
  });

  it("shows both on the owner's listings page", () => {
    const page = readFileSync(new URL("../app/my/page.tsx", import.meta.url), "utf8");
    expect(page).toContain("needsConfirmationSoon(listing, now) && listing.confirmBy ? (");
    expect(page).toContain(") : isExpired(listing) ? (");
  });
});
