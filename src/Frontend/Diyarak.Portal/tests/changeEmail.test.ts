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

import { changeEmail, saveContactPhone, type ChangeEmailState } from "@/app/my/actions";

const email = "new@example.test";
const start: ChangeEmailState = { step: "email", email: "" };
const atCode: ChangeEmailState = { step: "code", email };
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

describe("changeEmail (ADR-0269)", () => {
  it("sends a code to the new address and remembers it while the code works", async () => {
    expect(await changeEmail(start, form({ intent: "send", email: " New@Example.test" }))).toEqual(atCode);
    expect(managementFetch).toHaveBeenCalledWith("/api/auth/email/change-code", { method: "POST", json: { email } });
    const [name, value, options] = jar.set.mock.calls[0]!;
    expect([name, value, options.httpOnly]).toEqual(["diyarak_new_email", email, true]);
  });

  it("asks for an address before it sends anything", async () => {
    expect(await changeEmail(start, form({ intent: "send", email: "name@example" }))).toMatchObject({ step: "email", email: "name@example", error: expect.any(String) });
    expect(managementFetch).not.toHaveBeenCalled();
  });

  it("asks about an address that looks mistyped before a code is sent", async () => {
    const asked: ChangeEmailState = { step: "email", email: "new@gmial.com", suggestion: "new@gmail.com" };
    expect(await changeEmail(start, form({ intent: "send", email: "new@gmial.com" }))).toEqual(asked);
    expect(managementFetch).not.toHaveBeenCalled();
    expect(await changeEmail(asked, form({ intent: "meant", email: "new@gmial.com" }))).toEqual({ step: "code", email: "new@gmail.com" });
  });

  it("keeps the field for an earlier code when no other can be sent", async () => {
    refuse("identity.email.too_many_requests", 429);
    expect(await changeEmail(atCode, form({ intent: "send", email }))).toEqual({ ...atCode, error: expect.stringContaining("15 دقيقة") });
    refuse("identity.email.same_address", 400);
    expect(await changeEmail(start, form({ intent: "send", email: "new@example.test" }))).toEqual({ step: "email", email: "new@example.test", error: expect.stringContaining("بريد حسابك الآن") });
    expect(jar.set).not.toHaveBeenCalled();
  });

  it("moves the account and shows the new address", async () => {
    expect(await changeEmail(atCode, form({ intent: "confirm", email, code: "رمزك ١٢٣٤٥٦" }))).toEqual({ step: "done", email: "" });
    expect(managementFetch).toHaveBeenCalledWith("/api/auth/email/change", { method: "POST", json: { email, code: "123456" } });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_new_email");
    expect(revalidatePath).toHaveBeenCalledWith("/my/settings");
  });

  it("lets somebody try the code again, but not for an address that has an account", async () => {
    refuse("identity.email.verification_failed", 400);
    expect(await changeEmail(atCode, form({ intent: "confirm", email, code: "000000" }))).toEqual({ ...atCode, error: expect.stringContaining("غير صحيح") });
    expect(jar.delete).not.toHaveBeenCalled();
    refuse("identity.email.email_taken");
    expect(await changeEmail(atCode, form({ intent: "confirm", email, code: "123456" }))).toMatchObject({ step: "email", error: expect.stringContaining("حساب آخر") });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_new_email");
  });

  it("gives up without sending anything", async () => {
    expect(await changeEmail(atCode, form({ intent: "cancel", email }))).toEqual({ step: "email", email });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_new_email");
    expect(managementFetch).not.toHaveBeenCalled();
  });
});

describe("saveContactPhone (ADR-0290)", () => {
  const save = (contactPhone: string) => saveContactPhone({ phone: "" }, form({ contactPhone }));

  it("saves the number in the international form", async () => {
    expect(await save("٠٩٣٣ ٢٢٢ ١١١")).toEqual({ phone: "+963933222111", saved: true });
    expect(managementFetch).toHaveBeenCalledWith("/api/market/contact-phone", { method: "PUT", json: { phoneNumber: "+963933222111" } });
  });

  it("keeps what was typed when it cannot be saved", async () => {
    expect(await save("011 222")).toEqual({ phone: "011 222", error: expect.stringContaining("رقم جوال صحيح") });
    expect(managementFetch).not.toHaveBeenCalled();
    refuse("market.contact_phone.invalid", 400);
    expect(await save("0933222111")).toEqual({ phone: "0933222111", error: expect.any(String) });
  });
});
