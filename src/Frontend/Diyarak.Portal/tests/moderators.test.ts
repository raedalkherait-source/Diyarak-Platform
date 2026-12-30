import { beforeEach, describe, expect, it, vi } from "vitest";
import { moderatorNotice } from "@/lib/moderators";

const api = vi.hoisted(() => ({
  calls: [] as Array<{ path: string; init: unknown }>,
  reply: { ok: true, value: null } as { ok: true; value: null } | { ok: false; status: number; code: string | null },
  redirects: [] as string[],
}));

vi.mock("@/lib/managementApi", () => ({
  managementFetch: async (path: string, init: unknown) => {
    api.calls.push({ path, init });
    return api.reply;
  },
}));
vi.mock("next/cache", () => ({ revalidatePath: () => {} }));
vi.mock("next/navigation", () => ({
  redirect: (url: string) => {
    api.redirects.push(url);
    throw new Error("NEXT_REDIRECT");
  },
}));

const { addModerator, removeModerator } = await import("@/app/admin/moderators/actions");

function form(values: Record<string, string>): FormData {
  const data = new FormData();
  for (const [key, value] of Object.entries(values)) data.set(key, value);
  return data;
}

async function run(action: Promise<void>): Promise<string> {
  await expect(action).rejects.toThrow("NEXT_REDIRECT");
  return api.redirects.at(-1)!;
}

const userId = "0b7f4f0e-3c55-4a0a-9a51-8f9c7b2d1e10";

beforeEach(() => {
  api.calls.length = 0;
  api.redirects.length = 0;
  api.reply = { ok: true, value: null };
});

describe("adding a moderator", () => {
  it("sends the address as the API keeps it", async () => {
    expect(await run(addModerator(form({ email: " Name@Example.test" })))).toBe("/admin/moderators?result=added");
    expect(api.calls).toEqual([
      { path: "/api/moderation/moderators/", init: { method: "POST", json: { email: "name@example.test" }, allowForbidden: true } },
    ]);
  });

  it("refuses what is not an address without calling the API", async () => {
    expect(await run(addModerator(form({ email: "abc" })))).toBe("/admin/moderators?result=moderation.moderator.invalid_request");
    expect(api.calls).toEqual([]);
  });

  it("passes the API's moderator errors on, and nothing else", async () => {
    api.reply = { ok: false, status: 404, code: "moderation.moderator.account_not_found" };
    expect(await run(addModerator(form({ email: "name@example.test" })))).toBe("/admin/moderators?result=moderation.moderator.account_not_found");

    api.reply = { ok: false, status: 503, code: "<script>" };
    expect(await run(addModerator(form({ email: "name@example.test" })))).toBe("/admin/moderators?result=failed");
  });
});

describe("removing a moderator", () => {
  it("needs the confirmation box and a valid id", async () => {
    expect(await run(removeModerator(userId, form({})))).toBe("/admin/moderators?result=confirm_required");
    expect(await run(removeModerator("../queue", form({ confirm: "on" })))).toBe("/admin/moderators?result=moderation.moderator.not_found");
    expect(api.calls).toEqual([]);
  });

  it("deletes by account id", async () => {
    expect(await run(removeModerator(userId, form({ confirm: "on" })))).toBe("/admin/moderators?result=removed");
    expect(api.calls).toEqual([{ path: `/api/moderation/moderators/${userId}`, init: { method: "DELETE", allowForbidden: true } }]);
  });
});

describe("moderatorNotice", () => {
  it("explains results and ignores unknown values", () => {
    expect(moderatorNotice("added")?.ok).toBe(true);
    expect(moderatorNotice("removed")?.ok).toBe(true);
    expect(moderatorNotice("moderation.moderator.already_moderator")).toEqual({ ok: false, text: "صاحب هذا البريد مشرف أصلاً." });
    expect(moderatorNotice("confirm_required")?.ok).toBe(false);
    expect(moderatorNotice("failed")?.ok).toBe(false);
    expect(moderatorNotice("anything else")).toBeNull();
    expect(moderatorNotice(undefined)).toBeNull();
  });
});
