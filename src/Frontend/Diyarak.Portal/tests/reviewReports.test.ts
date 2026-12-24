import { existsSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { NextRequest } from "next/server";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { reportReasonLabels, reviewReportReasonLabels } from "@/lib/moderation";
import { reportCountText, reportedCountText } from "@/lib/reviewReports";

vi.mock("@/lib/managementApi", () => ({ apiBaseUrl: () => "http://api.test" }));

const { POST: reportReview } = await import("@/app/api/review-report/[id]/route");
const { POST: reportListing } = await import("@/app/api/report/[id]/route");

const portal = join(__dirname, "..");
const reviewId = "4f1c9a52-5a8e-4f43-9d7e-0c3b1b8e2a11";
const fetchMock = vi.fn<typeof fetch>();

function post(
  handler: typeof reportReview,
  id: string,
  body: unknown,
  headers: Record<string, string> = {},
): Promise<Response> {
  const request = new NextRequest(`http://portal.test/api/review-report/${id}`, {
    method: "POST",
    headers: { "Content-Type": "application/json", ...headers },
    body: typeof body === "string" ? body : JSON.stringify(body),
  });
  return handler(request, { params: Promise.resolve({ id }) });
}

beforeEach(() => {
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("review report route", () => {
  it("forwards a report to the API with the nearest client address", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 202 }));

    const response = await post(reportReview, reviewId, { reason: "PersonalInformation", comment: "x".repeat(600) }, {
      "X-Forwarded-For": "203.0.113.9, 198.51.100.7",
    });

    expect(response.status).toBe(202);
    expect(response.headers.get("Cache-Control")).toBe("no-store");
    expect(fetchMock).toHaveBeenCalledOnce();
    const [url, init] = fetchMock.mock.calls[0]!;
    expect(url).toBe(`http://api.test/api/market/public/reviews/${reviewId}/reports`);
    expect((init?.headers as Record<string, string>)["X-Forwarded-For"]).toBe("198.51.100.7");
    expect(JSON.parse(String(init?.body))).toEqual({ reason: "PersonalInformation", comment: "x".repeat(500) });
  });

  it("accepts the public site address, which differs from the address Next.js sees behind the proxy", async () => {
    // Behind Caddy, request.nextUrl.origin is http://localhost:3000 while browsers send the public origin.
    vi.stubEnv("PORTAL_PUBLIC_URL", "https://diyarak.app");
    fetchMock.mockResolvedValue(new Response(null, { status: 202 }));

    expect((await post(reportReview, reviewId, { reason: "Fake" }, { Origin: "https://diyarak.app" })).status).toBe(202);
    expect((await post(reportListing, reviewId, { reason: "Other" }, { Origin: "https://diyarak.app" })).status).toBe(202);
    expect((await post(reportReview, reviewId, { reason: "Fake" }, { Origin: "http://portal.test" })).status).toBe(202);
    expect((await post(reportReview, reviewId, { reason: "Fake" }, { Origin: "https://diyarak.app.evil.test" })).status).toBe(403);
    expect(fetchMock).toHaveBeenCalledTimes(3);
    vi.unstubAllEnvs();
  });

  it("refuses other sites, bad ids, bad bodies and listing reasons without calling the API", async () => {
    expect((await post(reportReview, reviewId, { reason: "Fake" }, { Origin: "https://evil.test" })).status).toBe(403);
    expect((await post(reportReview, "not-an-id", { reason: "Fake" })).status).toBe(400);
    expect((await post(reportReview, reviewId, "{not json")).status).toBe(400);
    expect((await post(reportReview, reviewId, null)).status).toBe(400);
    expect((await post(reportReview, reviewId, { reason: "FraudOrScam" })).status).toBe(400);
    expect((await post(reportReview, reviewId, { reason: "toString" })).status).toBe(400);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("passes on the API's refusals and answers 503 when it cannot be reached", async () => {
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 429 }));
    expect((await post(reportReview, reviewId, { reason: "Fake" })).status).toBe(429);
    fetchMock.mockResolvedValueOnce(new Response(null, { status: 404 }));
    expect((await post(reportReview, reviewId, { reason: "Fake" })).status).toBe(404);
    fetchMock.mockRejectedValueOnce(new TypeError("fetch failed"));
    expect((await post(reportReview, reviewId, { reason: "Fake" })).status).toBe(503);
  });

  it("keeps listing reports on their own route and reasons", async () => {
    fetchMock.mockResolvedValue(new Response(null, { status: 202 }));

    expect((await post(reportListing, reviewId, { reason: "Abusive" })).status).toBe(400);
    expect((await post(reportListing, reviewId, { reason: "FraudOrScam" })).status).toBe(202);
    expect(fetchMock.mock.calls[0]![0]).toBe(`http://api.test/api/market/public/listings/${reviewId}/reports`);
  });
});

describe("review report labels", () => {
  it("label every reason the API accepts", () => {
    // Mirrors ReviewReportReason; the API parses the names exactly.
    expect(Object.keys(reviewReportReasonLabels)).toEqual(["Abusive", "PersonalInformation", "Fake", "Advertising", "Other"]);
    expect(Object.keys(reportReasonLabels)).toContain("FraudOrScam");
  });

  it("count reports and reported reviews in Arabic", () => {
    expect([1, 2, 3, 10, 11, 25].map(reportCountText)).toEqual(["بلاغ واحد", "بلاغان", "3 بلاغات", "10 بلاغات", "11 بلاغاً", "25 بلاغاً"]);
    expect(reportedCountText(1, false)).toBe("تقييم واحد مبلّغ عنه");
    expect(reportedCountText(2, false)).toBe("تقييمان مبلّغ عنهما");
    expect(reportedCountText(4, false)).toBe("4 تقييمات مبلّغ عنها");
    expect(reportedCountText(12, false)).toBe("12 تقييماً مبلّغاً عنه");
    expect(reportedCountText(50, true)).toBe("50+ تقييماً مبلّغاً عنه");
  });
});

describe("review report form", () => {
  it("is offered under every public review and posts to the portal's own route", () => {
    const section = readFileSync(join(portal, "components", "ReviewSection.tsx"), "utf8");
    expect(section).toMatch(/<ReportForm\s+url=\{`\/api\/review-report\/\$\{review\.id\}`\}/);
    expect(existsSync(join(portal, "app", "api", "review-report", "[id]", "route.ts"))).toBe(true);
    expect(readFileSync(join(portal, "components", "ReportListing.tsx"), "utf8")).toContain("url={`/api/report/${listingId}`}");
  });

  it("lets moderators keep a review by dismissing its reports", () => {
    const actions = readFileSync(join(portal, "app", "admin", "actions.ts"), "utf8");
    expect(actions).toContain("/api/moderation/reviews/${reviewId}/dismiss-reports");
    const page = readFileSync(join(portal, "app", "admin", "reviews", "page.tsx"), "utf8");
    expect(page).toContain('managementFetch<ReportedReviewsResponse>("/api/moderation/reviews/reported"');
    expect(page).toContain("dismissReviewReports.bind(null, review.reviewId)");
  });
});
