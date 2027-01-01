import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";
import {
  moderationLogActionLabels,
  moderationLogPage,
  moderationLogSubjectHref,
  moderationLogSubjectLabels,
  parseModerationDetails,
  reviewSubjectHref,
  reviewSubjectLabels,
  shortenId,
} from "@/lib/moderation";

const root = join(__dirname, "..");

describe("moderation log labels", () => {
  it("label every action and subject the API can return", () => {
    // Mirrors ModerationLogAction / ModerationLogSubject, serialised in camelCase.
    const actions = [
      "listingSuspended", "listingReinstated", "listingReportsDismissed",
      "agencyVerified", "agencyRejected", "agencyPackageAssigned", "agencyPackageRevoked",
      "paymentConfirmed", "paymentRejected", "reviewRemoved", "listingKeptSuspended",
      "reviewReportsDismissed", "reviewReplyRemoved", "moderatorAdded", "moderatorRemoved", "unusualPriceAccepted", "accountTransferStarted", "accountTransferStopped", "publishingStopped", "publishingAllowed", "publishingNumberCleared", "listingApproved", "listingRejected",
      "supportMessageClosed", "projectChangesAccepted", "contractorChangesAccepted", "agencyApproved", "listingChangesAccepted", "agencySuspended", "agencyKeptSuspended", "agencyReinstated", "agencyReportsDismissed",
      "contractorApproved", "contractorRejected", "contractorSuspended", "contractorKeptSuspended", "contractorReinstated", "contractorReportsDismissed",
      "projectSuspended", "projectApproved", "projectRejected", "projectKeptSuspended", "projectReinstated", "projectReportsDismissed",
    ];
    expect(Object.keys(moderationLogActionLabels).sort()).toEqual([...actions].sort());
    expect(Object.keys(moderationLogSubjectLabels).sort()).toEqual(["account", "agency", "contractor", "listing", "moderator", "paymentOrder", "project", "review", "supportMessage"]);
    for (const value of [...Object.values(moderationLogActionLabels), ...Object.values(moderationLogSubjectLabels)])
      expect(value.trim().length).toBeGreaterThan(0);
  });

  it("links listings and agencies but not payment orders", () => {
    expect(moderationLogSubjectHref("listing", "abc")).toBe("/admin/listings/abc");
    expect(moderationLogSubjectHref("agency", "abc")).toBe("/admin/agencies/abc");
    expect(moderationLogSubjectHref("paymentOrder", "abc")).toBeNull();
    expect(moderationLogSubjectHref("review", "abc")).toBeNull();
    expect(moderationLogSubjectHref("moderator", "abc")).toBeNull();
  });
});

describe("parseModerationDetails", () => {
  it("splits key=value pairs and labels known keys", () => {
    expect(parseModerationDetails("packageId=p1; listingQuota=50; durationDays=90")).toEqual([
      { key: "packageId", label: "الباقة", value: "p1" },
      { key: "listingQuota", label: "حد الإعلانات", value: "50" },
      { key: "durationDays", label: "المدة بالأيام", value: "90" },
    ]);
  });

  it("keeps unknown keys and values that contain separators", () => {
    expect(parseModerationDetails("amount=25 USD; future=a=b")).toEqual([
      { key: "amount", label: "المبلغ", value: "25 $" },
      { key: "future", label: "future", value: "a=b" },
    ]);
  });

  it("says what was paid for and how much in words, and keeps what it does not know (ADR-0185)", () => {
    const values = (details: string) => parseModerationDetails(details).map((part) => part.value);
    expect(values("product=FeaturedListing7Days; amount=50000.00 SYP")).toEqual(["تمييز 7 أيام", "50,000 ل.س جديدة"]);
    expect(values("product=Banner; amount=many")).toEqual(["Banner", "many"]);
  });

  it("translates the reviewed type of a removed review", () => {
    expect(parseModerationDetails("reviewedType=agency; reviewedId=a1; rating=1").map((part) => [part.label, part.value])).toEqual([
      ["نوع المُقيَّم", "مكتب"],
      ["المُقيَّم", "a1"],
      ["النجوم", "1"],
    ]);
    expect(parseModerationDetails("reviewedType=contractor")[0]!.value).toBe("مقاول");
  });

  it("returns nothing for empty details", () => {
    expect(parseModerationDetails(null)).toEqual([]);
    expect(parseModerationDetails(" ; ")).toEqual([]);
  });
});

describe("shortenId", () => {
  it("shortens UUIDs only", () => {
    expect(shortenId("2f23708c-650d-40d2-9c10-935433086c25")).toBe("2f23708c");
    expect(shortenId("40")).toBe("40");
    expect(shortenId("25 USD")).toBe("25 USD");
  });
});

describe("moderationLogPage", () => {
  it("accepts pages 1 to 200 and falls back to 1", () => {
    expect(moderationLogPage(undefined)).toBe(1);
    expect(moderationLogPage("3")).toBe(3);
    expect(moderationLogPage("200")).toBe(200);
    for (const bad of ["0", "-1", "201", "1.5", "abc", ""]) expect(moderationLogPage(bad)).toBe(1);
  });
});

describe("admin pages", () => {
  it("link the moderation log from the moderation page and keep it out of search", () => {
    const admin = readFileSync(join(root, "app/admin/page.tsx"), "utf8");
    const logPage = readFileSync(join(root, "app/admin/log/page.tsx"), "utf8");
    expect(admin).toContain('href="/admin/log"');
    expect(logPage).toContain("robots: { index: false }");
    expect(logPage).toContain("/api/moderation/log?page=");
    expect(logPage).toContain("allowForbidden: true");
  });
});

describe("review moderation", () => {
  it("labels both reviewed types and links each to its public page", () => {
    expect(Object.keys(reviewSubjectLabels).sort()).toEqual(["agency", "contractor"]);
    expect(reviewSubjectHref("agency", "a1")).toBe("/agencies/a1");
    expect(reviewSubjectHref("contractor", "c1")).toBe("/contractors/c1");
  });

  it("is reachable from the moderation page, needs a reason and stays out of search", () => {
    const admin = readFileSync(join(root, "app/admin/page.tsx"), "utf8");
    const page = readFileSync(join(root, "app/admin/reviews/page.tsx"), "utf8");
    const actions = readFileSync(join(root, "app/admin/actions.ts"), "utf8");
    expect(admin).toContain('href="/admin/reviews"');
    expect(page).toContain("robots: { index: false }");
    expect(page).toMatch(/name="note" required maxLength=\{500\}/);
    expect(actions).toContain("/api/moderation/reviews/${reviewId}/${what}");
    expect(actions).toMatch(/note\.length === 0 \|\| note\.length > 500/);
  });
});
