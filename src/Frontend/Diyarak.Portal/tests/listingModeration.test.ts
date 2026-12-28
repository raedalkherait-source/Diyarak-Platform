import { readFileSync } from "node:fs";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { ManagementProperty } from "@/lib/listingForm";
import { awaitingReviewCount, changesText, moderationFacts, moderationListingHref, moderationPhotoSrc, type ModerationListing } from "@/lib/listingModeration";
import { moderationLogActionLabels } from "@/lib/moderation";

const session = vi.hoisted(() => ({ token: "moderator-token" as string | null }));
vi.mock("@/lib/managementApi", () => ({ apiBaseUrl: () => "http://api.test" }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => session.token }));

const { GET } = await import("@/app/admin/photo/[listingId]/[photoId]/route");

const listingId = "042ecc0e-8025-4104-948b-3d89c06756ed";
const photoId = "6a6f6b7d-c88c-4ddb-af4d-baf524f151e0";
const fetchMock = vi.fn<typeof fetch>();

const listing: ModerationListing = {
  listingId,
  status: "Suspended",
  publisherUserId: "10000000-0000-0000-0000-00000000000b",
  headline: "شقة في المزة",
  transactionIntent: "Sell",
  price: { isOnRequest: false, amount: 90000, currency: "USD", rentPeriod: null },
  moderationNote: "صور مضللة",
  closureReason: null,
  reviewRequestedAt: null,
};

const property: ManagementProperty = {
  propertyId: "8d3c6f1e-2f0a-4d6b-9f3e-2b1a0c9d8e7f",
  version: 3,
  category: "Apartment",
  address: { street: "شارع الفيلات", houseNumber: "12", postalCode: null, city: "دمشق", location: null, governorate: "Damascus", district: "المزة" },
  livingArea: { value: 120, unit: "SquareMeter" },
  totalRooms: 4,
  bedroomCount: 3,
  bathroomCount: 2,
  floorNumber: 0,
  buildingFloorCount: 5,
  legalTitleType: null,
  finishingLevel: null,
  commercialSubtype: null,
  features: ["Elevator"],
  constructionYear: 2010,
  parkingSpaceCount: null,
};

function get(ids: { listingId: string; photoId: string } = { listingId, photoId }): Promise<Response> {
  return GET(new Request(`http://portal.test/admin/photo/${ids.listingId}/${ids.photoId}`), { params: Promise.resolve(ids) });
}

beforeEach(() => {
  session.token = "moderator-token";
  fetchMock.mockReset();
  vi.stubGlobal("fetch", fetchMock);
});

afterEach(() => {
  vi.unstubAllGlobals();
});

describe("listing review page helpers", () => {
  it("links listings and their photos to the moderator pages, not the public ones", () => {
    expect(moderationListingHref(listingId)).toBe(`/admin/listings/${listingId}`);
    expect(moderationPhotoSrc(listingId, photoId)).toBe(`/admin/photo/${listingId}/${photoId}`);
  });

  it("lists the facts a moderator checks, leaving out empty ones", () => {
    expect(moderationFacts(listing, property)).toEqual([
      ["نوع العرض", "للبيع"],
      ["نوع العقار", "شقة"],
      ["المحافظة", "دمشق"],
      ["المدينة والحي", "المزة، دمشق"],
      ["العنوان", "شارع الفيلات 12"],
      ["المساحة", "120 م²"],
      ["عدد الغرف", "4"],
      ["غرف النوم", "3"],
      ["الحمامات", "2"],
      ["الطابق", "الطابق الأرضي من 5"],
      ["سنة البناء", "2010"],
    ]);
  });

  it("still shows the offer type when the property no longer exists", () => {
    expect(moderationFacts(listing, null)).toEqual([["نوع العرض", "للبيع"]]);
  });
});

describe("moderator photo route", () => {
  it("streams the photo with the session token and keeps it out of every cache", async () => {
    fetchMock.mockResolvedValue(new Response(new Uint8Array([0xff, 0xd8, 0xff]), { headers: { "Content-Type": "image/jpeg" } }));

    const response = await get();

    expect(fetchMock.mock.calls[0]?.[0]).toBe(`http://api.test/api/moderation/listings/${listingId}/photos/${photoId}/content`);
    expect(fetchMock.mock.calls[0]?.[1]).toMatchObject({ headers: { Authorization: "Bearer moderator-token" }, cache: "no-store" });
    expect(response.status).toBe(200);
    expect(new Uint8Array(await response.arrayBuffer())).toEqual(new Uint8Array([0xff, 0xd8, 0xff]));
    expect(response.headers.get("Content-Type")).toBe("image/jpeg");
    expect(response.headers.get("Cache-Control")).toBe("private, no-store");
  });

  it("answers 404 without calling the API when signed out or given invalid ids", async () => {
    session.token = null;
    expect((await get()).status).toBe(404);

    session.token = "moderator-token";
    expect((await get({ listingId: "../../api", photoId })).status).toBe(404);
    expect((await get({ listingId, photoId: "x" })).status).toBe(404);
    expect(fetchMock).not.toHaveBeenCalled();
  });

  it("answers 404 when the API refuses, so non-moderators learn nothing", async () => {
    for (const status of [401, 403, 404, 500]) {
      fetchMock.mockResolvedValueOnce(new Response(null, { status }));
      const response = await get();
      expect(response.status).toBe(404);
      expect(response.headers.get("Cache-Control")).toBe("no-store");
    }
  });
});

describe("moderation links", () => {
  const admin = readFileSync(new URL("../app/admin/page.tsx", import.meta.url), "utf8");

  it("open the review page from the reports queue, the suspended list, the listings waiting for review and those that changed", () => {
    expect(admin.match(/href=\{moderationListingHref\(listing\.listingId\)\}/g)).toHaveLength(4);
  });
});

describe("changes after publication (ADR-0204)", () => {
  it("are named in the order of the API", () => {
    const at = "2026-12-27T09:30:15Z";
    expect(changesText({ what: ["Headline", "Offer", "Photos", "Property", "Description"], previousHeadline: null, firstAt: at, lastAt: at })).toBe(
      "العنوان، نوع العرض أو صفة المعلن، صور جديدة، نوع العقار أو موقعه أو وضعه القانوني، الوصف",
    );
  });
});

describe("review requests", () => {
  const review = readFileSync(new URL("../app/admin/listings/[id]/page.tsx", import.meta.url), "utf8");
  const adminActions = readFileSync(new URL("../app/admin/actions.ts", import.meta.url), "utf8");

  it("counts the suspended listings whose owner asked for a review", () => {
    expect(awaitingReviewCount([])).toBe(0);
    expect(awaitingReviewCount([listing, { ...listing, reviewRequestedAt: "2026-12-23T09:00:00Z" }])).toBe(1);
  });

  it("lets moderators keep a listing suspended only with a new note for the owner", () => {
    expect(review).toMatch(/name="action" value="keep-suspended"/);
    expect(review).toMatch(/<input name="note" required maxLength=\{500\} \/>[\s\S]*إبقاء الإعلان موقوفاً/);
    expect(adminActions).toMatch(/actionsWithNote = new Set\(\["suspend", "keep-suspended", "reject"\]\)/);
    expect(moderationLogActionLabels.listingKeptSuspended).toBe("إبقاء إعلان موقوفاً");
  });

  it("marks requests with an inline pill, not the cover badge that sits over a photo", () => {
    const queue = readFileSync(new URL("../app/admin/page.tsx", import.meta.url), "utf8");
    const css = readFileSync(new URL("../app/globals.css", import.meta.url), "utf8");
    for (const page of [queue, review])
      expect(page).toMatch(/<span className="status status-review">\s*طلب المعلن المراجعة/);
    expect(css).toMatch(/^\.status-review \{ background: var\(--info-soft\); color: var\(--info\); \}$/m);
  });
});
