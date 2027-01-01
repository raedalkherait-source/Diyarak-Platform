import { readFileSync } from "node:fs";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { NextRequest } from "next/server";
import { ownerStatusCall, ownerStatusFormAction } from "@/lib/ownerListingStatus";

const api = vi.hoisted(() => ({ managementFetch: vi.fn(), token: "owner-token" as string | null }));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => api.token }));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));

const { GET, POST } = await import("@/app/my/listings/[id]/status/route");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const origin = "http://localhost:3000";

function post(fields: Record<string, string>, headers: Record<string, string> = { origin }) {
  return POST(
    new NextRequest(`${origin}/my/listings/${id}/status`, { method: "POST", body: new URLSearchParams(fields), headers }),
    { params: Promise.resolve({ id }) },
  );
}

describe("owner status calls", () => {
  it("maps each button to its API call and notices", () => {
    expect(ownerStatusCall(id, "pause", "")).toEqual({ path: `/api/market/listings/${id}/pause`, json: {}, success: "status-pause", failure: "status-failed" });
    expect(ownerStatusCall(id, "close", "Sold")?.json).toEqual({ reason: "Sold" });
    expect(ownerStatusCall(id, "review-request", "")).toEqual({
      path: `/api/market/listings/${id}/review-request`, json: {}, success: "review-requested", failure: "review-request-failed",
    });
    expect(ownerStatusCall(id, "withdraw", "")).toEqual({
      path: `/api/market/listings/${id}/withdraw`, json: {}, success: "withdrawn", failure: "withdraw-failed",
    });
    expect(ownerStatusCall(id, "confirm", "")).toEqual({
      path: `/api/market/listings/${id}/confirm`, json: {}, success: "confirmed", failure: "confirm-failed",
    });
  });

  it("refuses unknown actions, closing without a valid reason and invalid ids", () => {
    expect(ownerStatusCall(id, "publish", "")).toBeNull();
    expect(ownerStatusCall(id, "close", "")).toBeNull();
    expect(ownerStatusCall(id, "close", "Lost")).toBeNull();
    expect(ownerStatusCall("../admin", "pause", "")).toBeNull();
  });
});

describe("owner status route", () => {
  beforeEach(() => {
    api.managementFetch.mockReset();
    api.token = "owner-token";
  });

  it("calls the API and answers 303 to the listing page with the notice", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, value: null });

    const response = await post({ action: "review-request" });

    expect(response.status).toBe(303);
    expect(response.headers.get("location")).toBe(`/my/listings/${id}?notice=review-requested`);
    expect(response.headers.get("cache-control")).toBe("no-store");
    expect(api.managementFetch).toHaveBeenCalledWith(`/api/market/listings/${id}/review-request`, { method: "POST", json: {} });
  });

  it("shows the failure notice when the API refuses", async () => {
    api.managementFetch.mockResolvedValue({ ok: false, status: 409, code: "market.moderation.invalid_transition" });

    const response = await post({ action: "close", reason: "Withdrawn" });

    expect(response.headers.get("location")).toBe(`/my/listings/${id}?notice=status-failed`);
    expect(api.managementFetch).toHaveBeenCalledWith(`/api/market/listings/${id}/close`, { method: "POST", json: { reason: "Withdrawn" } });
  });

  it("withdraws a listing from review, or says why it could not", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: true, value: { listingId: id, version: 4 } });
    const withdrawn = await post({ action: "withdraw" });
    expect(withdrawn.headers.get("location")).toBe(`/my/listings/${id}?notice=withdrawn`);
    expect(api.managementFetch).toHaveBeenCalledWith(`/api/market/listings/${id}/withdraw`, { method: "POST", json: {} });

    // A moderator decided first: the listing is no longer waiting.
    api.managementFetch.mockResolvedValueOnce({ ok: false, status: 409, code: "market.listing_status.invalid_transition" });
    const refused = await post({ action: "withdraw" });
    expect(refused.headers.get("location")).toBe(`/my/listings/${id}?notice=withdraw-failed`);
  });

  it("confirms a published listing is still available, or says why it could not (ADR-0110)", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: true, value: { listingId: id, version: 5 } });
    const confirmed = await post({ action: "confirm" });
    expect(confirmed.headers.get("location")).toBe(`/my/listings/${id}?notice=confirmed`);
    expect(api.managementFetch).toHaveBeenCalledWith(`/api/market/listings/${id}/confirm`, { method: "POST", json: {} });

    // Paused meanwhile, by its owner or by expiry: resuming it confirms it instead.
    api.managementFetch.mockResolvedValueOnce({ ok: false, status: 409, code: "market.listing_status.invalid_transition" });
    const refused = await post({ action: "confirm" });
    expect(refused.headers.get("location")).toBe(`/my/listings/${id}?notice=confirm-failed`);
  });

  it("refuses posts from other sites or without an origin, before calling the API", async () => {
    expect((await post({ action: "pause" }, { origin: "https://evil.example" })).status).toBe(403);
    expect((await post({ action: "pause" }, {})).status).toBe(403);
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("sends signed-out owners and expired sessions to the login page with 303, not a repeated POST", async () => {
    api.token = null;
    expect((await post({ action: "pause" })).headers.get("location")).toMatch(/^\/login\?next=%2Fmy%2Flistings%2F[0-9a-f-]{36}%2Fstatus$/);

    api.token = "expired";
    api.managementFetch.mockRejectedValue(Object.assign(new Error("NEXT_REDIRECT"), { digest: "NEXT_REDIRECT;replace;/login?expired=1;307;" }));
    const response = await post({ action: "pause" });
    expect(response.status).toBe(303);
    expect(response.headers.get("location")).toBe("/login?expired=1");
  });

  it("sends the owner back to the listing page when they arrive here after signing in", async () => {
    const response = await GET(new NextRequest(`${origin}/my/listings/${id}/status`), { params: Promise.resolve({ id }) });
    expect(response.status).toBe(303);
    expect(response.headers.get("location")).toBe(`/my/listings/${id}`);

    const invalid = await GET(new NextRequest(`${origin}/my/listings/x/status`), { params: Promise.resolve({ id: "x" }) });
    expect(invalid.headers.get("location")).toBe("/my");
  });

  it("ignores unknown actions without calling the API", async () => {
    const response = await post({ action: "delete" });

    expect(response.headers.get("location")).toBe(`/my/listings/${id}?notice=status-failed`);
    expect(api.managementFetch).not.toHaveBeenCalled();
  });
});

describe("owner listing page", () => {
  const page = readFileSync(new URL("../app/my/listings/[id]/page.tsx", import.meta.url), "utf8");

  it("posts every status form to the route instead of a server action", () => {
    expect(ownerStatusFormAction(id)).toBe(`/my/listings/${id}/status`);
    expect(page.match(/<form method="post" action=\{statusAction\}/g)).toHaveLength(7);
    expect(page).not.toMatch(/changeListingStatus|requestListingReview/);
  });

  it("offers withdrawal only while the listing waits for review before publication", () => {
    const pending = page.slice(page.indexOf('{value.status === "PendingReview" ? ('), page.indexOf('{value.status === "Published" || value.status === "Paused" ? ('));
    expect(pending).toMatch(/<input type="hidden" name="action" value="withdraw" \/>\s*<button className="button secondary" type="submit">سحب من المراجعة<\/button>/);
    expect(page.match(/value="withdraw"/g)).toHaveLength(1);
  });

  it("asks whether publishing waits for review only for drafts, alongside the photos", () => {
    expect(page).toMatch(
      /Promise\.all\(\[\s*managementFetch<\{ items: ManagementPhoto\[\] \}>\(`\/api\/market\/listings\/\$\{id\}\/photos`\),\s*value\.status === "Draft" \? managementFetch<\{ required: boolean; ownCopies: OwnPhotoCopy\[\] \}>\(`\/api\/market\/listings\/review-before-publication\?listingId=\$\{id\}`\) : null,\s*\]\)/,
    );
    expect(page).toContain("reviewBeforePublication={reviewBeforePublication}");
  });

  it("offers confirmation only for published listings while expiry is on, and explains an expiry (ADR-0110)", () => {
    const status = page.slice(page.indexOf('{value.status === "Published" || value.status === "Paused" ? ('), page.indexOf("{editable && value.status !== \"Draft\" ? ("));
    expect(status).toMatch(
      /\{value\.status === "Published" && value\.confirmBy \? \(\s*<form method="post" action=\{statusAction\}>\s*<input type="hidden" name="action" value="confirm" \/>\s*<button className="button" type="submit">ما زال متاحاً<\/button>/,
    );
    expect(status).toContain("{isExpired(value) && value.expiredAt ? (");
    expect(page).toContain("نذكّرك برسالة قبل أسبوع من الموعد");
    expect(page.match(/value="confirm"/g)).toHaveLength(1);
  });

  it("offers the review request only while no request is waiting", () => {
    expect(page).toMatch(/\{value\.reviewRequestedAt \? null : \(\s*<form method="post" action=\{statusAction\}>\s*<input type="hidden" name="action" value="review-request" \/>/);
  });
});
