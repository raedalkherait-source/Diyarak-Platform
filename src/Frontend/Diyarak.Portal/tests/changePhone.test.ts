import { beforeEach, describe, expect, it, vi } from "vitest";

const jar = { set: vi.fn(), delete: vi.fn(), get: vi.fn() };
const managementFetch = vi.hoisted(() => vi.fn());
const revalidatePath = vi.hoisted(() => vi.fn());
const refreshPublicPages = vi.hoisted(() => vi.fn());
vi.mock("next/headers", () => ({ cookies: async () => jar }));
vi.mock("next/cache", () => ({ revalidatePath }));
vi.mock("next/navigation", () => ({ redirect: vi.fn() }));
vi.mock("@/lib/publicCache", () => ({ refreshPublicPages }));
vi.mock("@/lib/managementApi", () => ({ managementFetch, publicPost: vi.fn() }));
vi.mock("@/lib/session", () => ({ clearSession: vi.fn(), getRefreshToken: vi.fn() }));

import { changePhone, type ChangePhoneState } from "@/app/my/actions";

const phone = "+963933222111";
const start: ChangePhoneState = { step: "phone", phone: "" };
const atCode: ChangePhoneState = { step: "code", phone };
const form = (fields: Record<string, string>) => {
  const data = new FormData();
  Object.entries(fields).forEach(([name, value]) => data.set(name, value));
  return data;
};
const refuse = (code: string, status = 409) => managementFetch.mockResolvedValue({ ok: false, code, status });

beforeEach(() => {
  vi.clearAllMocks();
  managementFetch.mockResolvedValue({ ok: true, value: undefined });
});

describe("changePhone (ADR-0269)", () => {
  it("sends a code to the new number and remembers it while the code works", async () => {
    expect(await changePhone(start, form({ intent: "send", phone: "٠٩٣٣٢٢٢١١١" }))).toEqual(atCode);
    expect(managementFetch).toHaveBeenCalledWith("/api/auth/phone/change-code", { method: "POST", json: { phoneNumber: phone } });
    const [name, value, options] = jar.set.mock.calls[0]!;
    expect([name, value, options.httpOnly]).toEqual(["diyarak_new_phone", phone, true]);
  });

  it("asks for a mobile number before it sends anything", async () => {
    expect(await changePhone(start, form({ intent: "send", phone: "011 222" }))).toMatchObject({ step: "phone", phone: "011 222", error: expect.any(String) });
    expect(managementFetch).not.toHaveBeenCalled();
  });

  it("keeps the field for an earlier code when no other can be sent", async () => {
    refuse("identity.phone.too_many_requests", 429);
    expect(await changePhone(atCode, form({ intent: "send", phone }))).toEqual({ ...atCode, error: expect.stringContaining("15 دقيقة") });
    refuse("identity.phone.same_number", 400);
    expect(await changePhone(start, form({ intent: "send", phone: "0933222111" }))).toEqual({ step: "phone", phone: "0933222111", error: expect.stringContaining("رقم حسابك الآن") });
    expect(jar.set).not.toHaveBeenCalled();
  });

  it("moves the account and shows the new number everywhere", async () => {
    expect(await changePhone(atCode, form({ intent: "confirm", phone, code: "رمزك ١٢٣٤٥٦" }))).toEqual({ step: "done", phone: "" });
    expect(managementFetch).toHaveBeenCalledWith("/api/auth/phone/change", { method: "POST", json: { phoneNumber: phone, code: "123456" } });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_new_phone");
    expect(revalidatePath).toHaveBeenCalledWith("/my/settings");
    expect(refreshPublicPages).toHaveBeenCalled();
  });

  it("lets somebody try the code again, but not for a number that has an account", async () => {
    refuse("identity.phone.verification_failed", 400);
    expect(await changePhone(atCode, form({ intent: "confirm", phone, code: "000000" }))).toEqual({ ...atCode, error: expect.stringContaining("غير صحيح") });
    expect(jar.delete).not.toHaveBeenCalled();
    refuse("identity.phone.number_taken");
    expect(await changePhone(atCode, form({ intent: "confirm", phone, code: "123456" }))).toMatchObject({ step: "phone", error: expect.stringContaining("حساب آخر") });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_new_phone");
  });

  it("gives up without sending anything", async () => {
    expect(await changePhone(atCode, form({ intent: "cancel", phone }))).toEqual({ step: "phone", phone });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_new_phone");
    expect(managementFetch).not.toHaveBeenCalled();
  });
});
