import { readFileSync } from "node:fs";
import { join } from "node:path";
import { beforeEach, describe, expect, it, vi } from "vitest";

const managementFetch = vi.fn();
const revalidatePath = vi.fn();
const revalidateTag = vi.fn();

class Redirect extends Error {
  constructor(readonly location: string) {
    super(`redirect ${location}`);
  }
}

vi.mock("@/lib/managementApi", () => ({ managementFetch, publicPost: vi.fn() }));
vi.mock("@/lib/session", () => ({ clearSession: vi.fn(), getRefreshToken: vi.fn() }));
vi.mock("next/cache", () => ({ revalidatePath, revalidateTag }));
vi.mock("next/navigation", () => ({
  redirect: (location: string) => {
    throw new Redirect(location);
  },
}));

const actions = await import("@/app/my/actions");

const id = "84cd21eb-3e27-460b-87e5-c12b3c2f84f9";
const portal = join(__dirname, "..");

function form(fields: Record<string, string>): FormData {
  const data = new FormData();
  for (const [name, value] of Object.entries(fields)) data.set(name, value);
  return data;
}

async function redirectOf(action: Promise<unknown>): Promise<string> {
  const error = await action.then(() => null, (thrown: unknown) => thrown);
  expect(error).toBeInstanceOf(Redirect);
  return (error as Redirect).location;
}

beforeEach(() => {
  managementFetch.mockReset();
  revalidatePath.mockReset();
  revalidateTag.mockReset();
});

describe("off-plan project actions", () => {
  it("saves prices and units as they were typed, and refuses what is not a number", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: null });
    const fields = { version: "1", name: "مشروع", governorate: "Tartus", district: "المركز", totalUnits: "1,200", minPriceUsd: "50,000", maxPriceUsd: "٧٥٠٠٠" };

    expect(await actions.updateOffPlanProject(id, {}, form(fields))).toMatchObject({ status: "saved" });
    expect(managementFetch.mock.calls[0]![1].json).toMatchObject({ totalUnits: 1200, minPriceUsd: 50_000, maxPriceUsd: 75_000, expectedVersion: 1 });

    managementFetch.mockClear();
    for (const wrong of [{ totalUnits: "" }, { totalUnits: "1.5" }, { minPriceUsd: "abc" }, { maxPriceUsd: "0" }])
      expect(await actions.updateOffPlanProject(id, {}, form({ ...fields, ...wrong }))).toMatchObject({ status: "error" });
    expect(managementFetch).not.toHaveBeenCalled();

    managementFetch.mockResolvedValue({ ok: true, value: null });
    await actions.updateOffPlanProject(id, {}, form({ ...fields, minPriceUsd: "", maxPriceUsd: "" }));
    expect(managementFetch.mock.calls[0]![1].json).toMatchObject({ minPriceUsd: null, maxPriceUsd: null });
  });

  it("reports a failed publish instead of claiming success", async () => {
    managementFetch.mockResolvedValue({ ok: false, status: 409, code: "market.offplan.concurrent_modification" });

    const location = await redirectOf(actions.toggleOffPlanPublish(id, 2, true));

    expect(location).toBe("/my/projects?error=market.offplan.concurrent_modification");
    expect(managementFetch).toHaveBeenCalledWith(`/api/market/offplan/${id}/publish`, { method: "PUT", json: { expectedVersion: 2, publish: true } });
  });

  it("refreshes the public project pages after publishing", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: { isAwaitingApproval: true } });
    expect(await redirectOf(actions.toggleOffPlanPublish(id, 2, true))).toBe("/my/projects?notice=submitted");

    managementFetch.mockResolvedValue({ ok: true, value: { isAwaitingApproval: false } });
    expect(await redirectOf(actions.toggleOffPlanPublish(id, 2, true))).toBe("/my/projects?notice=published");
    expect(revalidatePath).toHaveBeenCalledWith("/my/projects");
    expect(revalidateTag).toHaveBeenCalledWith("public-pages", { expire: 0 });
  });

  it("deletes only after the box is ticked", async () => {
    expect(await redirectOf(actions.deleteOffPlanProject(id, form({})))).toBe("/my/projects?error=confirm_required");
    expect(managementFetch).not.toHaveBeenCalled();

    managementFetch.mockResolvedValue({ ok: true, value: null });
    expect(await redirectOf(actions.deleteOffPlanProject(id, form({ confirm: "yes" })))).toBe("/my/projects?notice=deleted");
    expect(managementFetch).toHaveBeenCalledWith(`/api/market/offplan/${id}`, { method: "DELETE" });
  });

  it("reports that a published project must be unpublished before it is deleted", async () => {
    managementFetch.mockResolvedValue({ ok: false, status: 409, code: "market.offplan.invalid_transition" });

    expect(await redirectOf(actions.deleteOffPlanProject(id, form({ confirm: "yes" })))).toBe("/my/projects?error=market.offplan.invalid_transition");
  });

  it("saves with the version the page last rendered, so a second save does not conflict", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: null });

    const state = await actions.updateOffPlanProject(id, {}, form({ version: "3", name: "أبراج الشام", governorate: "Damascus", district: "كفرسوسة", totalUnits: "120" }));

    expect(state).toEqual({ status: "saved", message: "تم حفظ التعديلات." });
    expect(managementFetch.mock.calls[0]?.[1]?.json).toMatchObject({ expectedVersion: 3, name: "أبراج الشام", totalUnits: 120 });
  });

  it("refuses to save without a valid version or project id", async () => {
    expect((await actions.updateOffPlanProject(id, {}, form({ version: "x" }))).status).toBe("error");
    expect((await actions.updateOffPlanProject("../agency", {}, form({ version: "1" }))).status).toBe("error");
    expect(managementFetch).not.toHaveBeenCalled();
  });
});

describe("contractor profile actions", () => {
  it("reports a failed publish instead of claiming success", async () => {
    managementFetch.mockResolvedValue({ ok: false, status: 503, code: null });

    expect(await redirectOf(actions.toggleContractorPublish(id, 1, true))).toBe("/my/contractor?error=503");
  });

  it("says whether the profile is public or waits for moderators", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: { isAwaitingApproval: true } });
    expect(await redirectOf(actions.toggleContractorPublish(id, 1, true))).toBe("/my/contractor?notice=submitted");
    managementFetch.mockResolvedValue({ ok: true, value: { isAwaitingApproval: false } });
    expect(await redirectOf(actions.toggleContractorPublish(id, 1, true))).toBe("/my/contractor?notice=published");
    expect(await redirectOf(actions.toggleContractorPublish(id, 1, false))).toBe("/my/contractor?notice=unpublished");
  });

  it("deletes only after the box is ticked, and explains a published profile cannot be deleted", async () => {
    expect(await redirectOf(actions.deleteContractor(id, form({})))).toBe("/my/contractor?error=confirm_required");
    expect(managementFetch).not.toHaveBeenCalled();

    managementFetch.mockResolvedValue({ ok: false, status: 400, code: "market.contractor.cannot_delete_published" });
    expect(await redirectOf(actions.deleteContractor(id, form({ confirm: "yes" })))).toBe("/my/contractor?error=market.contractor.cannot_delete_published");
  });

  it("saves with the version from the form", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: { isPhoneConfirmed: true } });

    await actions.updateContractor(id, {}, form({ version: "5", name: "ورشة", governorate: "Damascus", phone: "٠٩٤٤ ١١١ ٢٢٢" }));

    expect(managementFetch.mock.calls[0]?.[1]?.json).toMatchObject({ version: 5, name: "ورشة", phone: "+963944111222" });
    expect(revalidateTag).toHaveBeenCalledWith("public-pages", { expire: 0 });
  });
});

describe("the number of a contractor", () => {
  it("is refused before a request when no code can reach it", async () => {
    expect((await actions.createContractor({}, form({ name: "ورشة", phone: "011 222 3333" }))).status).toBe("error");
    expect((await actions.updateContractor(id, {}, form({ version: "5", phone: "" }))).status).toBe("error");
    expect(managementFetch).not.toHaveBeenCalled();
  });

  it("says when a new number has to be confirmed", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: { isPhoneConfirmed: false } });
    expect((await actions.updateContractor(id, {}, form({ version: "5", phone: "0944111222" }))).message).toContain("أكّد رقمك الجديد");
  });

  it("is confirmed with the code, also from a pasted message", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: null });
    expect(await redirectOf(actions.sendContractorPhoneCode(id))).toBe("/my/contractor?notice=code-sent");
    expect(await redirectOf(actions.confirmContractorPhone(id, form({ code: "رمزك ١٢٣٤٥٦" })))).toBe("/my/contractor?notice=phone-confirmed");
    expect(managementFetch.mock.calls[1]?.[1]?.json).toEqual({ code: "123456" });

    managementFetch.mockResolvedValue({ ok: false, status: 400, code: "identity.phone.verification_failed" });
    expect(await redirectOf(actions.confirmContractorPhone(id, form({ code: "1" })))).toBe("/my/contractor?error=identity.phone.verification_failed");
  });
});

describe("owner management pages", () => {
  // Both pages used to fetch from the browser or never load at all, so they always looked empty.
  it.each([
    ["app/my/projects/page.tsx", "/api/market/offplan"],
    ["app/my/contractor/page.tsx", "/api/market/contractor"],
  ])("%s loads its data on the server with the session", (file, path) => {
    const source = readFileSync(join(portal, file), "utf8");
    expect(source).not.toMatch(/^"use client"/);
    expect(source).not.toContain("fetch(\"/api/");
    expect(source).toContain(`managementFetch<`);
    expect(source).toContain(`("${path}")`);
  });

  it("has a message for every error code the API can send these pages", async () => {
    const { errorMessage } = await import("@/lib/errors");
    const fallback = errorMessage("unknown.code");
    for (const code of [
      "market.contractor.already_exists", "market.contractor.phone_not_confirmed", "market.contractor.phone_already_confirmed",
      "market.contractor.cannot_delete_published", "market.contractor.concurrent_modification",
      "market.contractor.invalid_request", "market.contractor.not_found", "market.offplan.concurrent_modification",
      "market.offplan.invalid_request", "market.offplan.invalid_transition", "market.offplan.not_an_agency",
      "market.offplan.not_found", "confirm_required",
    ]) expect(errorMessage(code), code).not.toBe(fallback);
  });
});
