import { beforeEach, describe, expect, it, vi } from "vitest";

const managementFetch = vi.fn();
vi.mock("server-only", () => ({}));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));
vi.mock("next/navigation", () => ({ redirect: (url: string) => { throw new Error(`redirect:${url}`); } }));
vi.mock("@/lib/managementApi", () => ({ managementFetch }));

const { createOffPlanProject } = await import("@/app/my/actions");
const id = "11111111-1111-4111-8111-111111111111";
const taken = { ok: false, status: 409, code: "market.offplan.identifier_taken" };
const saved = (isPublished: boolean) => ({ ok: true, status: 200, value: { items: [{ id, version: 3, isPublished }] } });
const done = { ok: true, status: 200, value: {} };

function send() {
  const form = new FormData();
  const fields = { name: "برج الشهباء", governorate: "Aleppo", district: "الشهباء", constructionStatus: "Planned", totalUnits: "10" };
  for (const [name, value] of Object.entries(fields)) form.set(name, value);
  return createOffPlanProject(id, { status: "idle" } as never, form);
}

beforeEach(() => managementFetch.mockReset());

describe("sending a new project", () => {
  it("saves it under the id of the form", async () => {
    managementFetch.mockResolvedValueOnce(done);
    await expect(send()).rejects.toThrow("redirect:/my/projects?notice=created");
    expect(managementFetch.mock.calls).toEqual([["/api/market/offplan", { method: "POST", json: expect.objectContaining({ projectId: id }) }]]);
  });

  it("changes what an earlier attempt saved instead of adding another", async () => {
    managementFetch.mockResolvedValueOnce(taken).mockResolvedValueOnce(saved(false)).mockResolvedValueOnce(done);
    await expect(send()).rejects.toThrow("redirect:/my/projects?notice=created");
    expect(managementFetch.mock.calls[2]).toEqual([
      `/api/market/offplan/${id}`,
      { method: "PUT", json: expect.objectContaining({ name: "برج الشهباء", expectedVersion: 3 }) },
    ]);
  });

  it("does not touch a project that was published in the meantime", async () => {
    managementFetch.mockResolvedValueOnce(taken).mockResolvedValueOnce(saved(true));
    await expect(send()).rejects.toThrow(new Error("redirect:/my/projects"));
    expect(managementFetch).toHaveBeenCalledTimes(2);
  });

  it("does not go on with an id that belongs to someone else", async () => {
    managementFetch.mockResolvedValueOnce(taken).mockResolvedValueOnce({ ok: true, status: 200, value: { items: [] } });
    expect(await send()).toMatchObject({ status: "error" });
    expect(managementFetch).toHaveBeenCalledTimes(2);
  });
});
