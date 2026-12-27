import { beforeEach, describe, expect, it, vi } from "vitest";

const jar = { set: vi.fn(), delete: vi.fn() };
const publicPost = vi.hoisted(() => vi.fn());
vi.mock("next/headers", () => ({ cookies: async () => jar }));
vi.mock("next/navigation", () => ({ redirect: (path: string) => { throw new Error(`redirect ${path}`); } }));
vi.mock("@/lib/managementApi", () => ({ publicPost }));
vi.mock("@/lib/session", () => ({ setSessionTokens: vi.fn() }));

import { requestCode, verifyCode, type LoginState } from "@/app/login/actions";

const phone = "+963912345678";
const atPhone: LoginState = { step: "phone", phone: "" };
const atCode: LoginState = { step: "code", phone };
const form = (fields: Record<string, string>) => {
  const data = new FormData();
  Object.entries(fields).forEach(([name, value]) => data.set(name, value));
  return data;
};

beforeEach(() => {
  vi.clearAllMocks();
  publicPost.mockResolvedValue({ ok: true, value: {} });
});

describe("requestCode", () => {
  it("remembers the number for as long as the code works", async () => {
    expect(await requestCode(atPhone, form({ phone: "0912345678" }))).toEqual(atCode);
    const [name, value, options] = jar.set.mock.calls[0]!;
    expect([name, value, options.httpOnly]).toEqual(["diyarak_code_phone", phone, true]);
    expect(options.expires.getTime() - Date.now()).toBeGreaterThan(4 * 60_000);
    expect(options.expires.getTime() - Date.now()).toBeLessThanOrEqual(5 * 60_000);
  });

  it("keeps the field for an earlier code when no other can be sent", async () => {
    publicPost.mockResolvedValue({ ok: false, status: 429, code: "identity.phone.too_many_requests" });
    expect(await requestCode(atCode, form({ phone }))).toEqual({ ...atCode, error: expect.stringContaining("15 دقيقة") });
    expect((await requestCode(atPhone, form({ phone: "0912345678" }))).step).toBe("phone");
    expect(jar.set).not.toHaveBeenCalled();
  });

  it("lets somebody correct the number without sending a code", async () => {
    expect(await requestCode(atCode, form({ phone, intent: "change" }))).toEqual({ step: "phone", phone });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_code_phone");
    expect(publicPost).not.toHaveBeenCalled();
  });
});

describe("verifyCode", () => {
  it.each([
    ["123456", "123456"],
    ["١٢٣ ٤٥٦", "123456"],
    ["رمز التحقق في ديارك: 123456\nلا تشارك هذا الرمز مع أحد.", "123456"],
    ["1234567", "1234567"],
    ["12", "12"],
  ])("reads the code from %j", async (typed, code) => {
    publicPost.mockResolvedValue({ ok: false, status: 400, code: "identity.phone.verification_failed" });
    expect((await verifyCode(atCode, form({ code: typed }))).step).toBe("code");
    expect(publicPost.mock.calls[0]![1]).toEqual({ phoneNumber: phone, code });
    expect(jar.delete).not.toHaveBeenCalled();
  });

  it("forgets the number after the sign-in", async () => {
    await expect(verifyCode(atCode, form({ code: "123456", next: "/my" }))).rejects.toThrow("redirect /my");
    expect(jar.delete).toHaveBeenCalledWith("diyarak_code_phone");
  });
});
