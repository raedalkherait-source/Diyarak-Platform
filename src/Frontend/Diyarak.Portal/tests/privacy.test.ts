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

  it("is linked from the footer", () => {
    expect(portalFile("app/layout.tsx")).toContain('<NavLink href="/privacy">سياسة الخصوصية</NavLink>');
  });

  it("is listed in the sitemap", async () => {
    const { default: sitemap } = await import("@/app/sitemap");
    const urls = (await sitemap()).map((entry) => new URL(entry.url).pathname);
    expect(urls).toContain("/privacy");
  });
});
