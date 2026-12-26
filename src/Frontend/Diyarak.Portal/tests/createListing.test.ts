import { beforeEach, describe, expect, it, vi } from "vitest";

type Call = { path: string; method: string; json?: Record<string, unknown> };
const calls: Call[] = [];
const answers: Record<string, unknown> = {};

vi.mock("server-only", () => ({}));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));
vi.mock("next/navigation", () => ({ redirect: (url: string) => { throw new Error(`redirect:${url}`); } }));
vi.mock("@/lib/managementApi", () => ({
  managementFetch: async (path: string, init: { method?: string; json?: Record<string, unknown> } = {}) => {
    const method = init.method ?? "GET";
    calls.push({ path, method, json: init.json });
    return answers[`${method} ${path}`] ?? { ok: true, status: 200, value: { version: 1 } };
  },
}));

const { createListing } = await import("@/app/my/actions");
const propertyId = "11111111-1111-4111-8111-111111111111";
const listingId = "22222222-2222-4222-8222-222222222222";
const taken = (kind: string) => ({ ok: false, status: 409, code: `market.${kind}.identifier_taken` });

function filled(ids: Record<string, string> = { propertyId, listingId }): FormData {
  const form = new FormData();
  const fields = { transactionIntent: "Sell", publishingRole: "Owner", headline: "شقة للبيع في حلب", governorate: "Aleppo", city: "حلب", category: "Apartment", priceMode: "known", priceAmount: "50000", priceCurrency: "USD", ...ids };
  for (const [name, value] of Object.entries(fields)) form.set(name, value);
  return form;
}

const steps = () => calls.map(({ method, path }) => `${method} ${path.replace("/api/market/", "")}`);

beforeEach(() => {
  calls.length = 0;
  for (const key of Object.keys(answers)) delete answers[key];
});

describe("sending a new listing", () => {
  it("saves it under the ids of the form", async () => {
    await expect(createListing({}, filled())).rejects.toThrow(`redirect:/my/listings/${listingId}?notice=created`);
    expect(steps()).toEqual(["POST properties", "POST listings", `PATCH listings/${listingId}`]);
    expect(calls[0]?.json).toMatchObject({ propertyId });
    expect(calls[1]?.json).toEqual({ propertyId, listingId });
  });

  it("updates what an earlier attempt saved instead of adding another", async () => {
    answers["POST /api/market/properties"] = taken("property");
    answers["POST /api/market/listings"] = taken("listing");
    answers[`GET /api/market/listings/${listingId}`] = { ok: true, status: 200, value: { version: 3, status: "Draft" } };
    answers[`GET /api/market/properties/${propertyId}`] = { ok: true, status: 200, value: { version: 2 } };

    await expect(createListing({}, filled())).rejects.toThrow(`redirect:/my/listings/${listingId}?notice=created`);
    expect(calls.find((call) => call.method === "PUT")?.json).toMatchObject({ version: 2, category: "Apartment" });
    expect(calls.at(-1)).toMatchObject({ method: "PATCH", json: { version: 3, headline: "شقة للبيع في حلب" } });
  });

  it("goes on when only the property was saved", async () => {
    answers["POST /api/market/properties"] = taken("property");
    answers[`GET /api/market/listings/${listingId}`] = { ok: false, status: 404, code: "market.listing.not_found" };

    await expect(createListing({}, filled())).rejects.toThrow("notice=created");
    expect(steps()).toContain("POST listings");
  });

  it("does not touch a listing that was published in the meantime", async () => {
    answers["POST /api/market/properties"] = taken("property");
    answers[`GET /api/market/listings/${listingId}`] = { ok: true, status: 200, value: { version: 4, status: "Published" } };

    await expect(createListing({}, filled())).rejects.toThrow(new Error(`redirect:/my/listings/${listingId}`));
    expect(calls.every((call) => call.method !== "PUT" && call.method !== "PATCH")).toBe(true);
  });

  it("does not save without ids", async () => {
    expect(await createListing({}, filled({}))).toMatchObject({ formError: expect.stringContaining("حدّث الصفحة") });
    expect(calls).toEqual([]);
  });
});
