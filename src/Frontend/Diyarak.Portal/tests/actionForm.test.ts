import { readdirSync, readFileSync } from "node:fs";
import { join } from "node:path";
import { beforeEach, describe, expect, it, vi } from "vitest";

const api = vi.hoisted(() => ({ managementFetch: vi.fn() }));
const clearSession = vi.hoisted(() => vi.fn());
vi.mock("server-only", () => ({}));
const revalidatePath = vi.hoisted(() => vi.fn());
vi.mock("next/cache", () => ({ revalidatePath, revalidateTag: vi.fn() }));
vi.mock("next/navigation", () => ({ redirect: (url: string) => { throw new Error(`redirect:${url}`); } }));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch, publicPost: vi.fn() }));
vi.mock("@/lib/session", () => ({ clearSession, getRefreshToken: vi.fn() }));
vi.mock("react", async (original) => ({ ...(await original<typeof import("react")>()), startTransition: (run: () => void) => run() }));

const admin = await import("@/app/admin/actions");
const my = await import("@/app/my/actions");
const { keepInput } = await import("@/lib/keepInput");
const id = "11111111-1111-4111-8111-111111111111";
const form = (fields: Record<string, string> = {}) => {
  const data = new FormData();
  for (const [name, value] of Object.entries(fields)) data.set(name, value);
  return data;
};
const fails = (status: number, code: string | null = null) => api.managementFetch.mockResolvedValue({ ok: false, status, code });

const buttons: Record<string, () => Promise<{ error?: string } | void>> = {
  moderate: () => admin.moderate(id, form({ action: "suspend", note: "سبب" })),
  decideAgency: () => admin.decideAgency(id, form({ decision: "verify" })),
  decidePayment: () => admin.decidePayment(id, form({ decision: "confirm" })),
  assignPackage: () => admin.assignPackage(id, id, form({ listingQuota: "10", durationDays: "30" })),
  revokePackage: () => admin.revokePackage(id, id, form({ confirm: "on" })),
  removeReview: () => admin.removeReview(id, form({ note: "سبب" })),
  dismissReviewReports: () => admin.dismissReviewReports(id),
  logoutEverywhere: () => my.logoutEverywhere(),
  setSavedSearchAlerts: () => my.setSavedSearchAlerts(id, true),
  deleteSavedSearch: () => my.deleteSavedSearch(id),
};

beforeEach(() => {
  api.managementFetch.mockReset();
  clearSession.mockReset();
  revalidatePath.mockReset();
});

describe("buttons that ask the server to do something", () => {
  it.each(Object.keys(buttons))("%s says when it failed", async (name) => {
    fails(503);
    expect((await buttons[name]?.())?.error).toContain("تعذر الاتصال بالخدمة");
  });

  it("does not claim that the other devices are signed out", async () => {
    fails(503);
    await my.logoutEverywhere();
    expect(clearSession).not.toHaveBeenCalled();
  });

  it("explains a decision that somebody else took first, and a lost role", async () => {
    fails(409, "market.payment.already_decided");
    expect((await buttons.decidePayment?.())?.error).toContain("مشرف آخر");
    // A refresh would take the item away together with the message.
    expect(revalidatePath).not.toHaveBeenCalled();
    fails(403);
    expect((await buttons.moderate?.())?.error).toContain("لم يعد حسابك مشرفاً");
  });

  it("asks for the reason instead of ignoring the button", async () => {
    for (const answer of [admin.decideAgency(id, form({ decision: "reject" })), admin.decidePayment(id, form({ decision: "reject" })), admin.moderate(id, form({ action: "reject" }))])
      expect((await answer).error).toContain("اكتب السبب");
    expect(api.managementFetch).not.toHaveBeenCalled();
  });

  it("has no error after a success", async () => {
    api.managementFetch.mockResolvedValue({ ok: true, status: 200, value: null });
    expect(await buttons.moderate?.()).toEqual({});
  });

  it("sends the button that was pressed", () => {
    let sent: FormData | undefined;
    const RealFormData = FormData;
    vi.stubGlobal("FormData", class extends RealFormData { constructor() { super(); } });
    keepInput((data) => { sent = data; })({ preventDefault() {}, currentTarget: {}, nativeEvent: { submitter: { name: "decision", value: "reject" } } } as never);
    vi.unstubAllGlobals();
    expect(sent?.get("decision")).toBe("reject");
  });

  it("goes through ActionForm on every page, and Enter cannot press another button", () => {
    const root = join(__dirname, "../app");
    const pages = readdirSync(root, { recursive: true, encoding: "utf8" }).filter((name) => name.endsWith(".tsx")).map((name) => [name, readFileSync(join(root, name), "utf8")] as const);
    expect(pages.filter(([, code]) => /<form action=\{(?!action\})/.test(code)).map(([name]) => name)).toEqual([]);
    for (const [name, code] of pages)
      for (const [text] of code.matchAll(/<ActionForm[\s\S]*?<\/ActionForm>/g)) expect(text.match(/type="submit"/g), name).toHaveLength(1);
  });
});
