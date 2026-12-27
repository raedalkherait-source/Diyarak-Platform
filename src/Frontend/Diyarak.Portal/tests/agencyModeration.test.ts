import { readFileSync } from "node:fs";
import { join } from "node:path";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { agencySearchHref, agencySearchText, packageState, packageStateClasses, packageStateLabels } from "@/lib/agencyModeration";

const managementFetch = vi.fn();
const revalidatePath = vi.fn();

vi.mock("@/lib/managementApi", () => ({ managementFetch }));
vi.mock("next/cache", () => ({ revalidatePath, revalidateTag: vi.fn() }));

const { assignPackage, revokePackage } = await import("@/app/admin/actions");

const agencyId = "11111111-1111-4111-8111-111111111111";
const packageId = "22222222-2222-4222-8222-222222222222";

function form(fields: Record<string, string>): FormData {
  const data = new FormData();
  for (const [name, value] of Object.entries(fields)) data.set(name, value);
  return data;
}

describe("agencySearchText", () => {
  it("turns phone numbers in any common form into E.164 so they match the owner's account", () => {
    expect(agencySearchText("0944 000 010")).toBe("+963944000010");
    expect(agencySearchText("00963944000010")).toBe("+963944000010");
    expect(agencySearchText("٠٩٤٤٠٠٠٠١٠")).toBe("+963944000010");
    expect(agencySearchText(" +963944000010 ")).toBe("+963944000010");
  });

  it("keeps names as typed, trimmed and capped at 100 characters", () => {
    expect(agencySearchText("  مكتب الشام ")).toBe("مكتب الشام");
    expect(agencySearchText("Damascus Homes")).toBe("Damascus Homes");
    expect(agencySearchText("x".repeat(150))).toHaveLength(100);
    expect(agencySearchText("   ")).toBe("");
    expect(agencySearchText(undefined)).toBe("");
  });

  it("builds page links that keep the search", () => {
    expect(agencySearchHref("", 1)).toBe("/admin/agencies");
    expect(agencySearchHref("مكتب", 2)).toBe(`/admin/agencies?q=${encodeURIComponent("مكتب")}&page=2`);
  });
});

describe("packageState", () => {
  const now = new Date("2026-12-22T09:00:00Z");

  it("is revoked before anything else, then active until it expires", () => {
    expect(packageState({ isRevoked: true, expiresAt: "2027-01-01T00:00:00Z" }, now)).toBe("revoked");
    expect(packageState({ isRevoked: false, expiresAt: "2027-01-01T00:00:00Z" }, now)).toBe("active");
    expect(packageState({ isRevoked: false, expiresAt: "2026-12-22T09:00:00Z" }, now)).toBe("expired");
  });

  it("labels and colours every state", () => {
    expect(Object.keys(packageStateLabels).sort()).toEqual(["active", "expired", "revoked"]);
    expect(Object.keys(packageStateClasses).sort()).toEqual(["active", "expired", "revoked"]);
  });
});

describe("package actions", () => {
  beforeEach(() => {
    managementFetch.mockReset().mockResolvedValue({ ok: true, value: null });
    revalidatePath.mockReset();
  });

  it("assigns a package and refreshes the agency page", async () => {
    await assignPackage(agencyId, packageId, form({ listingQuota: "50", durationDays: "30", note: " إيصال 123 " }));

    expect(managementFetch).toHaveBeenCalledWith(`/api/moderation/agencies/${agencyId}/packages`, {
      method: "POST",
      json: { listingQuota: 50, durationDays: 30, note: "إيصال 123", packageId },
      allowForbidden: true,
    });
    expect(revalidatePath).toHaveBeenCalledWith(`/admin/agencies/${agencyId}`);
  });

  it("shows a package that an earlier attempt added, and says so", async () => {
    managementFetch.mockResolvedValue({ ok: false, status: 409, code: "market.agency_package.identifier_taken" });
    const answer = await assignPackage(agencyId, packageId, form({ listingQuota: "50", durationDays: "30" }));
    expect(answer.error).toContain("أُضيفت هذه الباقة");
    expect(revalidatePath).toHaveBeenCalledWith(`/admin/agencies/${agencyId}`);
  });

  it("reads Arabic digits, and says which number is wrong", async () => {
    await assignPackage(agencyId, packageId, form({ listingQuota: "٥٠", durationDays: "٣٠" }));
    expect(managementFetch).toHaveBeenCalledWith(expect.any(String), expect.objectContaining({ json: expect.objectContaining({ listingQuota: 50, durationDays: 30 }) }));
    expect((await assignPackage(agencyId, packageId, form({ listingQuota: "50", durationDays: "400" }))).error).toContain("365");
  });

  it.each<Record<string, string>>([
    { listingQuota: "0", durationDays: "30" },
    { listingQuota: "2.5", durationDays: "30" },
    { listingQuota: "50", durationDays: "366" },
    { listingQuota: "50", durationDays: "" },
    { listingQuota: "50", durationDays: "30", note: "x".repeat(501) },
  ])("refuses an invalid package %o without calling the API", async (fields) => {
    await assignPackage(agencyId, packageId, form(fields));
    expect(managementFetch).not.toHaveBeenCalled();
  });

  it("revokes only with the confirmation box ticked", async () => {
    await revokePackage(agencyId, packageId, new FormData());
    expect(managementFetch).not.toHaveBeenCalled();

    await revokePackage(agencyId, packageId, form({ confirm: "on" }));
    expect(managementFetch).toHaveBeenCalledWith(`/api/moderation/agencies/${agencyId}/packages/${packageId}`, {
      method: "DELETE",
      allowForbidden: true,
    });
    expect(revalidatePath).toHaveBeenCalledWith(`/admin/agencies/${agencyId}`);
  });

  it("refuses malformed ids", async () => {
    await revokePackage("../agency", packageId, form({ confirm: "on" }));
    await assignPackage("not-an-id", packageId, form({ listingQuota: "5", durationDays: "5" }));
    await assignPackage(agencyId, "not-an-id", form({ listingQuota: "5", durationDays: "5" }));
    expect(managementFetch).not.toHaveBeenCalled();
  });
});

describe("agency moderation pages", () => {
  const app = join(__dirname, "..", "app");
  const page = readFileSync(join(app, "admin", "agencies", "[id]", "page.tsx"), "utf8");
  const home = readFileSync(join(app, "admin", "page.tsx"), "utf8");

  it("offer revocation only for active packages, behind a required confirmation", () => {
    expect(page).toContain('state === "active" ?');
    expect(page).toMatch(/type="checkbox" name="confirm" required/);
  });

  it("are linked from the moderation home and each pending agency", () => {
    expect(home).toContain('href="/admin/agencies"');
    expect(home).toContain("href={`/admin/agencies/${agency.agencyId}`}");
  });
});
