import { readFileSync } from "node:fs";
import { fileURLToPath } from "node:url";
import { describe, expect, it, vi } from "vitest";
import { publishingRulesHref, publishingRulesId } from "@/lib/terms";

vi.mock("server-only", () => ({}));
vi.mock("@/lib/api", async () => ({
  ...(await vi.importActual<typeof import("@/lib/resilience")>("@/lib/resilience")),
  getPriceReport: vi.fn(async () => null),
  searchListings: vi.fn(async () => null),
  listOffPlanProjects: vi.fn(async () => null),
  listAgencies: vi.fn(async () => null),
  listContractors: vi.fn(async () => null),
}));

const repoFile = (path: string) => readFileSync(fileURLToPath(new URL(`../../../../${path}`, import.meta.url)), "utf8");
const portalFile = (path: string) => readFileSync(fileURLToPath(new URL(`../${path}`, import.meta.url)), "utf8");

describe("terms of use (ADR-0205)", () => {
  const page = portalFile("app/terms/page.tsx");

  it("state the free quota and the period without confirmation that the API uses", () => {
    const quota = repoFile("src/Modules/Diyarak.Market.Company/AgencyPackage.cs").match(/DefaultFreeQuota = (\d+);/)?.[1];
    expect(quota).toBeDefined();
    expect(page).toContain(`مجاني حتى ${quota} إعلانات`);
    const days = repoFile("src/Hosts/Diyarak.Api/ListingExpiry/ListingExpiryServices.cs").match(/AfterDays \{ get; init; \} = (\d+);/)?.[1];
    expect(days).toBeDefined();
    expect(page).toContain(`إن مضى ${days} يوماً`);
  });

  it("name the button that owners find in their pages", () => {
    expect(page).toContain("«اطلب المراجعة»");
    for (const path of ["app/my/listings/[id]/page.tsx", "app/my/projects/page.tsx", "app/my/contractor/page.tsx", "app/my/agency/page.tsx"]) {
      expect(portalFile(path), path).toContain("اطلب المراجعة");
    }
  });

  it("are linked from the footer, before signing in, and where something was taken down", () => {
    expect(portalFile("app/layout.tsx")).toContain('<NavLink href="/terms">شروط الاستخدام</NavLink>');
    expect(portalFile("components/LoginForm.tsx")).toContain('<Link className="text-link" href="/terms">شروط الاستخدام</Link>');
    for (const path of ["app/my/listings/[id]/page.tsx", "app/my/projects/page.tsx", "app/my/contractor/page.tsx", "app/my/agency/page.tsx"]) {
      expect(portalFile(path), path).toContain("<RulesLink />");
    }
    expect(publishingRulesHref).toBe(`/terms#${publishingRulesId}`);
    expect(page).toContain("<h2 id={publishingRulesId}>");
  });

  it("are listed in the sitemap", async () => {
    const { default: sitemap } = await import("@/app/sitemap");
    expect((await sitemap()).map((entry) => new URL(entry.url).pathname)).toContain("/terms");
  });
});
