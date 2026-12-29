import { beforeEach, expect, it, vi } from "vitest";

const managementFetch = vi.hoisted(() => vi.fn());
vi.mock("@/lib/managementApi", () => ({ managementFetch }));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn() }));
vi.mock("next/navigation", () => ({ redirect: (path: string) => { throw new Error(`redirect ${path}`); } }));

const { startTransfer, stopTransfer } = await import("@/app/admin/transfers/actions");
const userId = "0b7f4f0e-3c55-4a0a-9a51-8f9c7b2d1e10";
const form = (values: Record<string, string>) => {
  const data = new FormData();
  Object.entries(values).forEach(([name, value]) => data.set(name, value));
  return data;
};
const filled = () => form({ oldPhone: "0933 000 333", newPhone: "٠٩٣٣٠٠٠٤٤٤", reason: "اتصلت به وعرف إعلاناته" });

beforeEach(() => {
  managementFetch.mockReset();
  managementFetch.mockResolvedValue({ ok: true, value: null });
});

it("starts a transfer between two numbers (ADR-0270)", async () => {
  await expect(startTransfer(filled())).rejects.toThrow("redirect /admin/transfers?result=started");
  expect(managementFetch).toHaveBeenCalledWith("/api/moderation/transfers/", {
    method: "POST",
    json: { oldPhoneNumber: "+963933000333", newPhoneNumber: "+963933000444", reason: "اتصلت به وعرف إعلاناته" },
    allowForbidden: true,
  });
});

it("answers in the form when a transfer cannot start", async () => {
  expect(await startTransfer(form({ oldPhone: "123", newPhone: "0933000444" }))).toEqual({ error: expect.stringContaining("رقمين") });
  expect(managementFetch).not.toHaveBeenCalled();
  managementFetch.mockResolvedValue({ ok: false, status: 409, code: "moderation.transfer.number_taken" });
  expect(await startTransfer(filled())).toEqual({ error: expect.stringContaining("للرقم الجديد حساب") });
});

it("stops a transfer, or says that it is over", async () => {
  await expect(stopTransfer(userId)).rejects.toThrow("redirect /admin/transfers?result=stopped");
  managementFetch.mockResolvedValue({ ok: false, status: 404, code: "moderation.transfer.not_found" });
  expect(await stopTransfer(userId)).toEqual({ error: expect.stringContaining("لم يعد") });
  managementFetch.mockClear();
  expect(await stopTransfer("../queue")).toEqual({ error: expect.any(String) });
  expect(managementFetch).not.toHaveBeenCalled();
});
