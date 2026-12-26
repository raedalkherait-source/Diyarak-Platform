import { beforeEach, describe, expect, it, vi } from "vitest";

const api = vi.hoisted(() => ({ managementFetch: vi.fn() }));
vi.mock("server-only", () => ({}));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));

const { bulkImportCsv } = await import("@/app/my/actions");

async function upload(value: { created: number; failed: number; repeated: number[] }) {
  api.managementFetch.mockResolvedValue({ ok: true, status: 200, value: { ...value, problems: [] } });
  const form = new FormData();
  form.append("csv", new File(["x"], "a.csv"));
  return bulkImportCsv({}, form);
}

beforeEach(() => api.managementFetch.mockReset());

describe("the result of an import", () => {
  it("is no failure when the agency already has every listing", async () => {
    expect(await upload({ created: 0, failed: 0, repeated: [2, 3] })).toMatchObject({ status: "success", message: expect.stringContaining("موجودة لديك أصلاً"), repeated: [2, 3] });
  });

  it("is a failure when nothing was saved because of mistakes", async () => {
    expect(await upload({ created: 0, failed: 1, repeated: [2] })).toMatchObject({ status: "error", repeated: [2] });
  });

  it("names the rows left out beside those saved", async () => {
    expect(await upload({ created: 1, failed: 0, repeated: [2] })).toMatchObject({ status: "success", created: 1, repeated: [2] });
  });
});
