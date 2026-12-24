import { beforeEach, describe, expect, it, vi } from "vitest";

const managementFetch = vi.fn();
const revalidatePath = vi.fn();
const publicPost = vi.fn();

vi.mock("@/lib/managementApi", () => ({ managementFetch, publicPost }));
vi.mock("@/lib/session", () => ({ clearSession: vi.fn(), getRefreshToken: vi.fn(), setSessionTokens: vi.fn() }));
vi.mock("@/lib/api", () => ({ publicListingsTag: "public-listings" }));
vi.mock("next/navigation", () => ({ redirect: vi.fn() }));
vi.mock("next/cache", () => ({ revalidatePath, revalidateTag: vi.fn() }));

const { currentFirst, deviceLabel, isSessionId } = await import("@/lib/devices");
const { signOutDevice } = await import("@/app/my/actions");
const { verifyCode } = await import("@/app/login/actions");

const sessionId = "6f1c0d0e-8025-4104-948b-3d89c06756ed";

describe("deviceLabel", () => {
  it.each([
    ["chrome", "android", "Chrome على Android"],
    ["safari", "ios", "Safari على iPhone أو iPad"],
    ["edge", "windows", "Edge على Windows"],
    ["samsungInternet", "android", "Samsung Internet على Android"],
    ["firefox", "macOS", "Firefox على Mac"],
    ["other", "linux", "متصفح على Linux"],
    ["other", "other", "جهاز غير معروف"],
    [null, null, "جهاز غير معروف"],
  ] as const)("names %s on %s", (browser, platform, label) => {
    expect(deviceLabel({ browser, platform })).toBe(label);
  });

  it("lists the current device first and keeps the others in the API's order", () => {
    const session = (id: string, isCurrent: boolean) =>
      ({ id, isCurrent, signedInAt: "", lastUsedAt: "", expiresAt: "", browser: null, platform: null });

    expect(currentFirst([session("a", false), session("b", false), session("c", true)]).map((s) => s.id)).toEqual(["c", "a", "b"]);
  });

  it("accepts only session ids", () => {
    expect(isSessionId(sessionId)).toBe(true);
    expect(isSessionId("../account")).toBe(false);
    expect(isSessionId("")).toBe(false);
  });
});

describe("signOutDevice", () => {
  beforeEach(() => {
    managementFetch.mockReset();
    revalidatePath.mockReset();
  });

  it("signs the device out and refreshes the settings page", async () => {
    managementFetch.mockResolvedValue({ ok: true, value: null });

    expect(await signOutDevice(sessionId, {}, new FormData())).toEqual({});
    expect(managementFetch).toHaveBeenCalledWith(`/api/auth/sessions/${sessionId}`, { method: "DELETE" });
    expect(revalidatePath).toHaveBeenCalledWith("/my/settings");
  });

  it("treats a device that already ended as signed out", async () => {
    managementFetch.mockResolvedValue({ ok: false, status: 404, code: "identity.session.not_found" });

    expect(await signOutDevice(sessionId, {}, new FormData())).toEqual({});
    expect(revalidatePath).toHaveBeenCalledWith("/my/settings");
  });

  it.each([
    ["identity.session.stale", 409, "استُخدم هذا الجهاز للتو. حاول مرة أخرى."],
    [null, 503, "تعذر الاتصال بالخدمة حالياً. حاول مرة أخرى بعد قليل."],
  ])("explains a refusal (%s, %i)", async (code, status, message) => {
    managementFetch.mockResolvedValue({ ok: false, status, code });

    expect((await signOutDevice(sessionId, {}, new FormData())).error).toBe(message);
    expect(revalidatePath).not.toHaveBeenCalled();
  });

  it("never sends anything but a session id to the API", async () => {
    expect((await signOutDevice("../account", {}, new FormData())).error).toBe("حدّث الصفحة وحاول مجدداً.");
    expect(managementFetch).not.toHaveBeenCalled();
  });
});

describe("verifyCode", () => {
  it("asks for the browser's User-Agent to be forwarded so the API can name the device", async () => {
    publicPost.mockResolvedValue({ ok: false, status: 400, code: "identity.phone.verification_failed" });
    const form = new FormData();
    form.set("code", "123 456");

    await verifyCode({ step: "code", phone: "+963912345678" }, form);

    expect(publicPost).toHaveBeenCalledWith(
      "/api/auth/phone/verify",
      { phoneNumber: "+963912345678", code: "123456" },
      { forwardUserAgent: true },
    );
  });
});
