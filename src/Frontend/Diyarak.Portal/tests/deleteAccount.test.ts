import { beforeEach, describe, expect, it, vi } from "vitest";

const managementFetch = vi.fn();
const clearSession = vi.fn();
const redirect = vi.fn((url: string) => {
  throw new Error(`redirect:${url}`);
});

vi.mock("@/lib/managementApi", () => ({ managementFetch, publicPost: vi.fn() }));
vi.mock("@/lib/session", () => ({ clearSession, getRefreshToken: vi.fn() }));
vi.mock("@/lib/api", () => ({ publicListingsTag: "public-listings" }));
vi.mock("next/navigation", () => ({ redirect }));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));

const { deleteAccount } = await import("@/app/my/actions");

function confirmed(): FormData {
  const form = new FormData();
  form.set("confirm", "yes");
  return form;
}

describe("deleteAccount", () => {
  beforeEach(() => {
    managementFetch.mockReset();
    clearSession.mockReset();
    redirect.mockClear();
  });

  it("refuses without the confirmation and never calls the API", async () => {
    const state = await deleteAccount({}, new FormData());

    expect(state.error).toBe("أكّد أنك تريد حذف حسابك نهائياً.");
    expect(managementFetch).not.toHaveBeenCalled();
  });

  it("deletes the account, clears the session and confirms on the login page", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: null });

    await expect(deleteAccount({}, confirmed())).rejects.toThrow("redirect:/login?accountDeleted=1");

    expect(managementFetch).toHaveBeenCalledWith("/api/account", { method: "DELETE" });
    expect(clearSession).toHaveBeenCalledOnce();
  });

  it.each([
    ["market.account_delete.agency_owned", 409, "حسابك مرتبط بمكتب عقاري. تواصل معنا لإغلاق المكتب أولاً، ثم احذف حسابك."],
    ["market.account_delete.concurrent_modification", 409, "تغيّرت بيانات حسابك أثناء الحذف. حاول مرة أخرى."],
    [null, 503, "تعذر الاتصال بالخدمة حالياً. حاول مرة أخرى بعد قليل."],
    [null, 500, "تعذر حذف الحساب. حاول مرة أخرى."],
  ])("keeps the session and explains a refusal (%s, %i)", async (code, status, message) => {
    managementFetch.mockResolvedValue({ ok: false, status, code });

    const state = await deleteAccount({}, confirmed());

    expect(state.error).toBe(message);
    expect(clearSession).not.toHaveBeenCalled();
    expect(redirect).not.toHaveBeenCalled();
  });
});
