import sharp from "sharp";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { NextRequest } from "next/server";
import type { ManagementProperty } from "@/lib/listingForm";

const api = vi.hoisted(() => ({ managementFetch: vi.fn(), token: "owner-token" as string | null }));
const cache = vi.hoisted(() => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => api.token }));
vi.mock("next/cache", () => cache);

const { nextLoad } = await import("@/lib/formClient");
const { propertyFormValues } = await import("@/lib/listingForm");
const { listingFormUrl } = await import("@/lib/listingFormStates");
const routes = {
  edit: await import("@/app/my/listings/[id]/edit/route"),
  property: await import("@/app/my/listings/[id]/property/route"),
  publish: await import("@/app/my/listings/[id]/publish/route"),
  payment: await import("@/app/my/listings/[id]/payment/route"),
  "photos/upload": await import("@/app/my/listings/[id]/photos/upload/route"),
};

const id = "6f1c0d0e-8025-4104-948b-3d89c06756ed";
const propertyId = "0b9e5a0e-7a43-4c43-9a55-5d3c1f0e8f11";
const origin = "http://localhost:3000";
const json = { origin, accept: "application/json" };

type Route = keyof typeof routes;

function post(route: Route, fields: Record<string, string | File>, headers: Record<string, string> = json, listingId = id) {
  const body = new FormData();
  for (const [key, value] of Object.entries(fields)) body.append(key, value);
  return routes[route].POST(new NextRequest(`${origin}${listingFormUrl(listingId, route)}`, { method: "POST", body, headers }), {
    params: Promise.resolve({ id: listingId }),
  });
}

async function reply(response: Response | Promise<Response>) {
  const answered = await response;
  expect(answered.status).toBe(200);
  expect(answered.headers.get("cache-control")).toBe("no-store");
  return answered.json();
}

const validEdit = {
  version: "7",
  transactionIntent: "Sell",
  publishingRole: "Owner",
  headline: "شقة للبيع في حلب",
  priceMode: "fixed",
  priceAmount: "75000",
  priceCurrency: "USD",
  allowCalls: "on",
};

const stored: ManagementProperty = {
  propertyId,
  version: 4,
  category: "Apartment",
  address: { street: null, houseNumber: null, postalCode: null, city: "دمشق", location: null, governorate: "Damascus", district: null },
  livingArea: { value: 150, unit: "SquareMeter" },
  usableArea: null,
  totalRooms: 4,
  bedroomCount: 3,
  bathroomCount: 2,
  furnishingQuality: null,
  features: [],
  constructionYear: null,
  lastModernizationYear: null,
  commercialSubtype: null,
  salesArea: null,
  totalArea: null,
  parkingSpaceCount: null,
  legalTitleType: null,
  finishingLevel: null,
  floorNumber: 2,
  buildingFloorCount: null,
};

function propertyForm(overrides: Record<string, string> = {}): Record<string, string> {
  const fields: Record<string, string> = { propertyId, version: "4" };
  for (const [key, value] of Object.entries(propertyFormValues(stored)))
    if (typeof value === "string") fields[key] = value;
  return { ...fields, ...overrides };
}

const expired = Object.assign(new Error("NEXT_REDIRECT"), { digest: "NEXT_REDIRECT;replace;/login?expired=1;307;" });

beforeEach(() => {
  api.managementFetch.mockReset();
  api.token = "owner-token";
  cache.revalidatePath.mockReset();
  cache.revalidateTag.mockReset();
});

describe("nextLoad", () => {
  const here = "https://diyarak.app/my/listings/1?notice=updated#photos";

  it("assigns another page", () => {
    expect(nextLoad(here, "/my/listings/1?notice=published")).toEqual({ reload: false, href: "https://diyarak.app/my/listings/1?notice=published" });
  });

  it("reloads when only the fragment differs or nothing does, since assigning would just scroll", () => {
    expect(nextLoad(here, "/my/listings/1?notice=updated")).toEqual({ reload: true, href: "https://diyarak.app/my/listings/1?notice=updated" });
    expect(nextLoad(here, here)).toEqual({ reload: true, href: here });
  });

  it("never leaves the site", () => {
    expect(nextLoad(here, "https://example.com/my")).toEqual({ reload: false, href: "https://diyarak.app/my" });
  });
});

describe("edit form route", () => {
  it("saves with the version the form was rendered from and loads the page with a notice", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, value: {} });

    expect(await reply(post("edit", validEdit))).toEqual({ location: `/my/listings/${id}?notice=updated`, saved: true });
    const [path, init] = api.managementFetch.mock.calls[0]!;
    expect(path).toBe(`/api/market/listings/${id}`);
    expect(init.method).toBe("PATCH");
    expect(init.json).toMatchObject({ version: 7, headline: "شقة للبيع في حلب", price: { isOnRequest: false, amount: 75000, currency: "USD" } });
    expect(cache.revalidateTag).toHaveBeenCalledWith("public-pages", { expire: 0 });
  });

  it("returns field errors and the typed values without calling the API", async () => {
    const answer = await reply(post("edit", { ...validEdit, priceAmount: "abc" }));
    expect(answer.errors.priceAmount).toBeTruthy();
    expect(answer.values.headline).toBe("شقة للبيع في حلب");
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("asks for a reload when the version is missing", async () => {
    const { version: _version, ...fields } = validEdit;
    expect(await reply(post("edit", fields))).toEqual({ formError: "حدّث الصفحة وحاول مجدداً." });
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("shows the API's refusal in Arabic and keeps the values", async () => {
    api.managementFetch.mockResolvedValue({ ok: false, status: 409, code: "market.listing.concurrent_modification" });
    const answer = await reply(post("edit", validEdit));
    expect(answer.formError).toBe("تغيّر الإعلان في مكان آخر. حدّث الصفحة وحاول مجدداً.");
    expect(answer.values.headline).toBe("شقة للبيع في حلب");
    expect(cache.revalidatePath).not.toHaveBeenCalled();
  });
});

describe("property form route", () => {
  it("re-reads the property, replaces it and loads the page with a notice", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: true, value: stored }).mockResolvedValueOnce({ ok: true, value: { ...stored, version: 5 } });

    expect(await reply(post("property", propertyForm({ floorNumber: "3" })))).toEqual({ location: `/my/listings/${id}?notice=property-updated`, saved: true, version: 5 });
    expect(api.managementFetch.mock.calls[0]![0]).toBe(`/api/market/properties/${propertyId}`);
    const [path, init] = api.managementFetch.mock.calls[1]!;
    expect(path).toBe(`/api/market/properties/${propertyId}`);
    expect(init.method).toBe("PUT");
    expect(init.json.floorNumber).toBe(3);
  });

  it("reports an edit made elsewhere instead of overwriting it", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: true, value: { ...stored, version: 5 } });
    const answer = await reply(post("property", propertyForm()));
    expect(answer.formError).toBe("تغيّرت تفاصيل العقار في مكان آخر. حدّث الصفحة وحاول مجدداً.");
    expect(api.managementFetch).toHaveBeenCalledTimes(1);
  });

  it("asks for a reload when the property id is not one", async () => {
    expect(await reply(post("property", propertyForm({ propertyId: "../identity" })))).toEqual({ formError: "حدّث الصفحة وحاول مجدداً." });
    expect(api.managementFetch).not.toHaveBeenCalled();
  });
});

describe("publish route", () => {
  it("publishes the version shown and loads the page with a notice", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, value: {} });
    expect(await reply(post("publish", { version: "3" }))).toEqual({ location: `/my/listings/${id}?notice=published` });
    expect(api.managementFetch).toHaveBeenCalledWith(`/api/market/listings/${id}/publish`, { method: "POST", json: { version: 3 } });
    expect(cache.revalidatePath).toHaveBeenCalledWith("/my");
  });

  it("tells the owner when the draft waits for a moderator instead", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, value: null, status: 202 });
    expect(await reply(post("publish", { version: "3" }))).toEqual({ location: `/my/listings/${id}?notice=submitted` });
  });

  it("explains a full package", async () => {
    api.managementFetch.mockResolvedValue({ ok: false, status: 409, code: "market.listing.quota_exceeded" });
    expect(await reply(post("publish", { version: "3" }))).toEqual({
      error: "وصلت إلى حد الإعلانات النشطة في باقتك. أنهِ إعلاناً منشوراً أو اشترك في باقة أكبر.",
    });
  });
});

describe("payment route", () => {
  it("sends the order and loads the page with a notice", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, value: {} });
    const fields = { product: "FeaturedListing7Days", method: "BankTransfer", reference: "  TX-1  " };
    expect(await reply(post("payment", fields))).toEqual({ location: `/my/listings/${id}?notice=payment-submitted` });
    expect(api.managementFetch).toHaveBeenCalledWith("/api/market/payments/orders", {
      method: "POST",
      json: { listingId: id, product: "FeaturedListing7Days", method: "BankTransfer", reference: "TX-1" },
    });
  });

  it("explains a pending order", async () => {
    api.managementFetch.mockResolvedValue({ ok: false, status: 409, code: "market.payment.pending_exists" });
    expect(await reply(post("payment", { product: "p", method: "m", reference: "TX-1" }))).toEqual({
      status: "error",
      message: "لديك طلب دفع قيد المراجعة لهذا الإعلان.",
    });
  });
});

describe("photo upload route", () => {
  it("sends the photo's bytes and leaves loading the page to the uploader", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, value: {} });
    const photo = new File([new Uint8Array([1, 2, 3])], "red.png", { type: "image/png" });

    expect(await reply(post("photos/upload", { photo }))).toEqual({ ok: true });
    const [path, init] = api.managementFetch.mock.calls[0]!;
    expect(path).toBe(`/api/market/listings/${id}/photos`);
    expect([...init.body]).toEqual([1, 2, 3]);
    expect(init.contentType).toBe("application/octet-stream");
    expect(cache.revalidatePath).toHaveBeenCalledWith(`/my/listings/${id}`);
  });

  it("sends how a photo looks, to find copies of it (ADR-0313)", async () => {
    const stripes = await sharp(Buffer.from('<svg xmlns="http://www.w3.org/2000/svg" width="90" height="60"><rect width="40" height="60"/><rect x="50" y="20" width="30" height="40" fill="red"/></svg>')).flatten({ background: "#fff" }).png().toBuffer();
    api.managementFetch.mockResolvedValue({ ok: true, value: null });
    await reply(post("photos/upload", { photo: new File([new Uint8Array(stripes)], "x.png") }));
    expect(api.managementFetch.mock.calls.at(-1)?.[0]).toMatch(new RegExp(`/photos\\?fingerprint=[0-9a-f]{16}$`));
  });

  it("sends the photo's own id, and says when trying again may help (ADR-0146)", async () => {
    const photo = new File([new Uint8Array([1])], "x.png");
    const photoId = "49dcb706-e9be-4569-80d5-fa121cd1357c";
    api.managementFetch.mockResolvedValue({ ok: false, status: 503, code: null });
    expect(await reply(post("photos/upload", { photo, photoId }))).toMatchObject({ ok: false, retry: true });
    expect(api.managementFetch.mock.calls.at(-1)?.[0]).toBe(`/api/market/listings/${id}/photos?photoId=${photoId}`);

    api.managementFetch.mockResolvedValue({ ok: false, status: 400, code: "market.listing_photo.invalid_image" });
    expect(await reply(post("photos/upload", { photo, photoId: "x&y=1" }))).toEqual({ ok: false, error: "الملف ليس صورة صالحة." });
    expect(api.managementFetch.mock.calls.at(-1)?.[0]).toBe(`/api/market/listings/${id}/photos`);
  });

  it("refuses a post without a photo", async () => {
    expect(await reply(post("photos/upload", { photo: "not a file" }))).toEqual({ ok: false, error: "اختر صورة." });
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("shows the API's refusal", async () => {
    api.managementFetch.mockResolvedValue({ ok: false, status: 400, code: "market.listing_photo.limit_reached" });
    const photo = new File([new Uint8Array([1])], "x.png");
    expect(await reply(post("photos/upload", { photo }))).toEqual({ ok: false, error: "وصلت إلى الحد الأقصى (30 صورة)." });
  });
});

describe("every form route", () => {
  it.each(Object.keys(routes) as Route[])("%s refuses a post from another site", async (route) => {
    const response = await post(route, {}, { origin: "https://evil.example", accept: "application/json" });
    expect(response.status).toBe(403);
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it.each(Object.keys(routes) as Route[])("%s sends a signed-out owner to the login page, back to the listing", async (route) => {
    api.token = null;
    expect(await reply(post(route, {}))).toEqual({ location: `/login?next=${encodeURIComponent(`/my/listings/${id}`)}` });
  });

  it("follows an expired session to the login page", async () => {
    api.managementFetch.mockRejectedValue(expired);
    expect(await reply(post("publish", { version: "1" }))).toEqual({ location: "/login?expired=1" });
  });

  it("sends a listing id that is not one to the owner's listings", async () => {
    expect(await reply(post("publish", { version: "1" }, json, "nope"))).toEqual({ location: "/my" });
  });

  it("answers a plain post, sent before the page's script was ready, with 303", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, value: {} });
    const saved = await post("edit", validEdit, { origin });
    expect(saved.status).toBe(303);
    expect(saved.headers.get("location")).toBe(`/my/listings/${id}?notice=updated`);

    const refused = await post("edit", { ...validEdit, priceAmount: "abc" }, { origin });
    expect(refused.status).toBe(303);
    expect(refused.headers.get("location")).toBe(`/my/listings/${id}?notice=form-failed`);
  });

  it.each(Object.keys(routes) as Route[])("%s opens the listing page on GET, as after signing in", async (route) => {
    const response = await routes[route].GET(new NextRequest(`${origin}${listingFormUrl(id, route)}`), { params: Promise.resolve({ id }) });
    expect(response.status).toBe(303);
    expect(response.headers.get("location")).toBe(`/my/listings/${id}`);
  });
});
