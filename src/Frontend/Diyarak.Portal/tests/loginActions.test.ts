import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { beforeEach, describe, expect, it, vi } from "vitest";

const jar = { set: vi.fn(), delete: vi.fn() };
const publicPost = vi.hoisted(() => vi.fn());
vi.mock("next/headers", () => ({ cookies: async () => jar }));
vi.mock("next/navigation", () => ({ redirect: (path: string) => { throw new Error(`redirect ${path}`); } }));
vi.mock("@/lib/managementApi", () => ({ publicPost }));
vi.mock("@/lib/session", () => ({ setSessionTokens: vi.fn() }));

import { requestCode, verifyCode, type LoginState } from "@/app/login/actions";
import { codeLifetimeMs } from "@/lib/sessionCookies";

const email = "name@example.test";
const atEmail: LoginState = { step: "email", email: "" };
const atCode: LoginState = { step: "code", email };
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
  it("remembers the address for as long as the code works", async () => {
    expect(await requestCode(atEmail, form({ email: "Name@Example.test " }))).toEqual(atCode);
    const [name, value, options] = jar.set.mock.calls[0]!;
    expect([name, value, options.httpOnly]).toEqual(["diyarak_code_email", email, true]);
    expect(options.expires.getTime() - Date.now()).toBeGreaterThan(4 * 60_000);
    expect(options.expires.getTime() - Date.now()).toBeLessThanOrEqual(codeLifetimeMs);
  });

  it("keeps the field for an earlier code when no other can be sent", async () => {
    publicPost.mockResolvedValue({ ok: false, status: 429, code: "identity.email.too_many_requests" });
    expect(await requestCode(atCode, form({ email }))).toEqual({ ...atCode, error: expect.stringContaining("15 دقيقة") });
    expect((await requestCode(atEmail, form({ email: "Name@Example.test " }))).step).toBe("email");
    expect(jar.set).not.toHaveBeenCalled();
  });

  it("lets somebody correct the address without sending a code", async () => {
    expect(await requestCode(atCode, form({ email, intent: "change" }))).toEqual({ step: "email", email });
    expect(jar.delete).toHaveBeenCalledWith("diyarak_code_email");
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
    publicPost.mockResolvedValue({ ok: false, status: 400, code: "identity.email.verification_failed" });
    expect((await verifyCode(atCode, form({ code: typed }))).step).toBe("code");
    expect(publicPost.mock.calls[0]![1]).toEqual({ email, code });
    expect(jar.delete).not.toHaveBeenCalled();
  });

  it("forgets the address after the sign-in", async () => {
    await expect(verifyCode(atCode, form({ code: "123456", next: "/my" }))).rejects.toThrow("redirect /my");
    expect(jar.delete).toHaveBeenCalledWith("diyarak_code_email");
  });
});

it("the portal and the API agree on how long a code works", () => {
  const read = (path: string) => readFileSync(fileURLToPath(new URL(`../${path}`, import.meta.url)), "utf8");
  const api = read("../../Application/Diyarak.Platform.Identity.Application/RequestEmailVerificationUseCase.cs");
  const minutes = Number(/CodeLifetime = TimeSpan\.FromMinutes\((\d+)\)/.exec(api)?.[1]);
  expect(codeLifetimeMs).toBe(minutes * 60_000);
  for (const file of ["components/LoginForm.tsx", "components/EmailSection.tsx", "app/privacy/page.tsx"])
    expect(read(file)).toContain(`${minutes} دقيقة`);
});
