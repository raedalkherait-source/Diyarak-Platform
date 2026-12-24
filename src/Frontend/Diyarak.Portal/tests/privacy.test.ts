import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { describe, expect, it, vi } from "vitest";

vi.mock("@/lib/api", () => ({
  searchListings: vi.fn(async () => null),
  listOffPlanProjects: vi.fn(async () => null),
  listContractors: vi.fn(async () => null),
}));

const repoFile = (path: string) => readFileSync(fileURLToPath(new URL(`../../../../${path}`, import.meta.url)), "utf8");
const portalFile = (path: string) => readFileSync(fileURLToPath(new URL(`../${path}`, import.meta.url)), "utf8");

describe("privacy policy", () => {
  it("states the backup retention the deployment actually uses", () => {
    const script = repoFile("deploy/backup/backup.sh").match(/BACKUP_RETENTION_DAYS:=(\d+)/)?.[1];
    const compose = repoFile("deploy/compose.production.yaml").match(/BACKUP_RETENTION_DAYS:-(\d+)/)?.[1];
    expect(script).toBeDefined();
    expect(compose).toBe(script);
    const page = portalFile("app/privacy/page.tsx");
    expect(page).toContain(`بعد ${script} يوماً`);
    expect(page).toContain(`حتى ${script} يوماً`);
  });

  it("states the sign-in data retention the API actually uses", () => {
    const retention = repoFile("src/Application/Diyarak.Platform.Identity.Application/SignInDataRetention.cs");
    expect(retention).toMatch(/ChallengeRetention = TimeSpan\.FromDays\(1\);/);
    expect(retention).toMatch(/EndedSessionRetention = TimeSpan\.FromDays\(1\);/);
    const cleanup = repoFile("src/Hosts/Diyarak.Api/Authentication/Phone/SignInDataCleanupServices.cs");
    expect(cleanup).toMatch(/public bool Enabled \{ get; init; \} = true;/);
    const page = portalFile("app/privacy/page.tsx");
    expect(page).toContain("نحذف تلقائياً كل رمز دخول بعد يوم من طلبه");
    expect(page).toMatch(/ونحذف كل جلسة بعد\s+يوم من انتهائها/);
  });

  it("is linked from the footer", () => {
    expect(portalFile("app/layout.tsx")).toContain('<NavLink href="/privacy">سياسة الخصوصية</NavLink>');
  });

  it("is listed in the sitemap", async () => {
    const { default: sitemap } = await import("@/app/sitemap");
    const urls = (await sitemap()).map((entry) => new URL(entry.url).pathname);
    expect(urls).toContain("/privacy");
  });
});
