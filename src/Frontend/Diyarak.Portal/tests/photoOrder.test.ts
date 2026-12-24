import { beforeEach, describe, expect, it, vi } from "vitest";
import { NextRequest } from "next/server";

const api = vi.hoisted(() => ({ managementFetch: vi.fn(), token: "owner-token" as string | null }));
const cache = vi.hoisted(() => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => api.token }));
vi.mock("next/cache", () => cache);
vi.mock("@/lib/api", () => ({ publicListingsTag: "public-listings" }));

const { isPhotoMove, movedOrder, photoFormAction, photosPage } = await import("@/lib/photoOrder");
const { GET, POST } = await import("@/app/my/listings/[id]/photos/route");

const id = "6f1c0d0e-8025-4104-948b-3d89c06756ed";
const [a, b, c] = ["0b9f3f0e-1111-4c3e-9b41-2f1c5c1d2a01", "0b9f3f0e-2222-4c3e-9b41-2f1c5c1d2a02", "0b9f3f0e-3333-4c3e-9b41-2f1c5c1d2a03"];
const origin = "http://localhost:3000";
const photosUrl = `/api/market/listings/${id}/photos`;

function photos(...ids: string[]) {
  return { ok: true, value: { items: ids.map((photoId, position) => ({ photoId, position })) } };
}

function post(fields: Record<string, string>, headers: Record<string, string> = { origin }) {
  return POST(
    new NextRequest(`${origin}${photoFormAction(id)}`, { method: "POST", body: new URLSearchParams(fields), headers }),
    { params: Promise.resolve({ id }) },
  );
}

describe("movedOrder", () => {
  it.each([
    [c, "cover", [c, a, b]],
    [b, "earlier", [b, a, c]],
    [b, "later", [a, c, b]],
    [a, "earlier", [a, b, c]],
    [c, "later", [a, b, c]],
    [a, "cover", [a, b, c]],
  ] as const)("moves %s to %s", (photoId, move, expected) => {
    expect(movedOrder([a, b, c], photoId, move)).toEqual(expected);
  });

  it("gives null for a photo that is no longer there", () => {
    expect(movedOrder([a, b], c, "cover")).toBeNull();
  });

  it("accepts only the three moves", () => {
    expect(["cover", "earlier", "later"].every(isPhotoMove)).toBe(true);
    expect(isPhotoMove("first")).toBe(false);
  });
});

describe("photo buttons route", () => {
  beforeEach(() => {
    api.managementFetch.mockReset();
    api.token = "owner-token";
    cache.revalidatePath.mockReset();
    cache.revalidateTag.mockReset();
  });

  it("works out the order from the photos as they are now and returns to the photos with 303", async () => {
    api.managementFetch.mockResolvedValueOnce(photos(a, b, c)).mockResolvedValueOnce({ ok: true, value: null });

    const response = await post({ photo: c, action: "cover" });

    expect(response.status).toBe(303);
    expect(response.headers.get("location")).toBe(`/my/listings/${id}#photos`);
    expect(response.headers.get("cache-control")).toBe("no-store");
    expect(api.managementFetch).toHaveBeenLastCalledWith(`${photosUrl}/order`, { method: "PUT", json: { photoIds: [c, a, b] } });
    expect(cache.revalidatePath).toHaveBeenCalledWith(`/listings/${id}`);
    expect(cache.revalidateTag).toHaveBeenCalledWith("public-listings");
  });

  it("saves nothing when the photo is already where it was asked to go", async () => {
    api.managementFetch.mockResolvedValueOnce(photos(a, b, c));

    const response = await post({ photo: a, action: "earlier" });

    expect(response.headers.get("location")).toBe(`/my/listings/${id}#photos`);
    expect(api.managementFetch).toHaveBeenCalledTimes(1);
    expect(cache.revalidateTag).not.toHaveBeenCalled();
  });

  it("shows the current photos with a notice when they changed elsewhere", async () => {
    api.managementFetch.mockResolvedValueOnce(photos(a, b));
    expect((await post({ photo: c, action: "later" })).headers.get("location")).toBe(`/my/listings/${id}?notice=photo-outdated#photos`);

    api.managementFetch.mockResolvedValueOnce(photos(a, b)).mockResolvedValueOnce({ ok: false, status: 409, code: "market.listing_photo.order_outdated" });
    expect((await post({ photo: b, action: "cover" })).headers.get("location")).toBe(`/my/listings/${id}?notice=photo-outdated#photos`);
  });

  it("shows the failure notice when the API refuses", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: false, status: 503, code: null });
    expect((await post({ photo: b, action: "cover" })).headers.get("location")).toBe(photosPage(id, "photo-failed"));

    api.managementFetch.mockResolvedValueOnce(photos(a, b)).mockResolvedValueOnce({ ok: false, status: 409, code: "market.listing_photo.listing_not_editable" });
    expect((await post({ photo: b, action: "cover" })).headers.get("location")).toBe(photosPage(id, "photo-failed"));
  });

  it("deletes a photo, and treats one already gone as done", async () => {
    api.managementFetch.mockResolvedValueOnce({ ok: true, value: null });
    expect((await post({ photo: b, action: "delete" })).headers.get("location")).toBe(`/my/listings/${id}#photos`);
    expect(api.managementFetch).toHaveBeenCalledWith(`${photosUrl}/${b}`, { method: "DELETE" });
    expect(cache.revalidatePath).toHaveBeenCalledWith(`/my/listings/${id}`);

    api.managementFetch.mockResolvedValueOnce({ ok: false, status: 404, code: "market.listing_photo.not_found" });
    expect((await post({ photo: b, action: "delete" })).headers.get("location")).toBe(`/my/listings/${id}#photos`);

    api.managementFetch.mockResolvedValueOnce({ ok: false, status: 409, code: "market.listing_photo.listing_not_editable" });
    expect((await post({ photo: b, action: "delete" })).headers.get("location")).toBe(photosPage(id, "photo-failed"));
  });

  it("refuses unknown buttons and photo ids before calling the API", async () => {
    expect((await post({ photo: b, action: "first" })).headers.get("location")).toBe(photosPage(id, "photo-failed"));
    expect((await post({ photo: "../admin", action: "cover" })).headers.get("location")).toBe(photosPage(id, "photo-failed"));
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("refuses posts from other sites or without an origin, before calling the API", async () => {
    expect((await post({ photo: b, action: "delete" }, { origin: "https://evil.example" })).status).toBe(403);
    expect((await post({ photo: b, action: "delete" }, {})).status).toBe(403);
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("sends signed-out owners and expired sessions to the login page with 303", async () => {
    api.token = null;
    expect((await post({ photo: b, action: "delete" })).headers.get("location")).toBe("/login");

    api.token = "expired";
    api.managementFetch.mockRejectedValue(Object.assign(new Error("NEXT_REDIRECT"), { digest: "NEXT_REDIRECT;replace;/login?expired=1;307;" }));
    const response = await post({ photo: b, action: "delete" });
    expect(response.status).toBe(303);
    expect(response.headers.get("location")).toBe("/login?expired=1");
  });

  it("answers a GET, as after signing in, with the photos", async () => {
    const response = await GET(new NextRequest(`${origin}${photoFormAction(id)}`), { params: Promise.resolve({ id }) });
    expect(response.status).toBe(303);
    expect(response.headers.get("location")).toBe(`/my/listings/${id}#photos`);
  });
});
