import { renderToStaticMarkup } from "react-dom/server";
import { beforeEach, describe, expect, it, vi } from "vitest";

const api = vi.hoisted(() => ({ getAgency: vi.fn(), listOffPlanProjects: vi.fn(), listReviews: vi.fn(), getSubjectRating: vi.fn() }));
vi.mock("server-only", () => ({}));
vi.mock("next/cache", () => ({ revalidatePath: vi.fn(), revalidateTag: vi.fn() }));
vi.mock("next/navigation", async (original) => ({ ...(await original<object>()), useRouter: () => ({ refresh: vi.fn() }), usePathname: () => "/agencies", useSearchParams: () => new URLSearchParams() }));
vi.mock("@/lib/session", () => ({ getSessionToken: async () => null }));
vi.mock("@/lib/api", async () => ({ ...(await import("@/lib/resilience")), ...api }));

const { default: AgencyPage } = await import("@/app/agencies/[id]/page");
const { default: ProjectsPage } = await import("@/app/projects/(index)/page");
const { ApiUnavailableError } = await import("@/lib/resilience");

const id = "042ecc0e-8025-4104-948b-3d89c06756ed";
const project = (n: number) => ({
  id: `00000000-0000-0000-0000-00000000000${n}`, name: `برج ${n}`, description: null, governorate: "Aleppo", district: "الفرقان", constructionStatus: "Planned",
  totalUnits: 10, minPriceUsd: null, maxPriceUsd: null, expectedCompletion: null, photos: [], agency: { id, name: "مكتب الأمل", isVerified: true },
});
const projects = (count: number, hasMore = false) => ({ items: Array.from({ length: count }, (_, n) => project(n)), hasMore });
const agencyPage = async (page?: string) => renderToStaticMarkup(await AgencyPage({ params: Promise.resolve({ id }), searchParams: Promise.resolve({ page }) }));
const projectsPage = async (query: { page?: string; governorate?: string; agency?: string }) => renderToStaticMarkup(await ProjectsPage({ searchParams: Promise.resolve(query) }));

beforeEach(() => {
  vi.clearAllMocks();
  api.getAgency.mockResolvedValue({ agency: { agencyId: id, name: "مكتب الأمل", description: null, governorate: "Aleppo", city: "حلب", verified: true }, items: [], hasMore: false });
  api.listOffPlanProjects.mockResolvedValue(projects(0));
  api.listReviews.mockResolvedValue({ items: [], hasMore: false });
  api.getSubjectRating.mockResolvedValue({ average: 0, count: 0 });
});

describe("projects on the page of their agency (ADR-0210)", () => {
  it("shows them instead of saying that there are no listings", async () => {
    api.listOffPlanProjects.mockResolvedValue(projects(2));
    const html = await agencyPage();
    expect(api.listOffPlanProjects).toHaveBeenCalledWith(1, undefined, id);
    expect(html).toContain("مشاريع المكتب على المخطط");
    expect(html).toContain("برج 1");
    expect(html).not.toContain("لا توجد إعلانات منشورة");
    expect(html).not.toContain("0 إعلان");
    expect(html).not.toContain("كل مشاريع المكتب");
  });

  it("shows six, and leads to the others", async () => {
    api.listOffPlanProjects.mockResolvedValue(projects(7));
    const html = await agencyPage();
    expect(html.match(/project-card/g)).toHaveLength(6);
    expect(html).toContain(`href="/projects?agency=${id}"`);
  });

  it("leaves the page of an agency without projects as it was", async () => {
    const html = await agencyPage();
    expect(html).toContain("لا توجد إعلانات منشورة");
    expect(html).not.toContain("مشاريع المكتب");
  });

  it("says so when they cannot be read, and keeps the rest of the page", async () => {
    api.listOffPlanProjects.mockRejectedValue(new ApiUnavailableError("down"));
    const html = await agencyPage();
    expect(html).toContain("تعذّر تحميل مشاريع المكتب الآن");
    expect(html).toContain("مكتب الأمل");
  });

  it("does not ask for them on later pages of the listings", async () => {
    await agencyPage("2");
    expect(api.listOffPlanProjects).not.toHaveBeenCalled();
  });

  it("keeps the agency while its projects are filtered and paged", async () => {
    api.listOffPlanProjects.mockResolvedValue(projects(2, true));
    const html = await projectsPage({ agency: id, governorate: "Aleppo" });
    expect(api.listOffPlanProjects).toHaveBeenCalledWith(1, "Aleppo", id);
    expect(html).toContain(`governorate=Aleppo&amp;agency=${id}&amp;page=2`);
    expect(html).toContain(`href="/agencies/${id}"`);
    expect(html).toContain('href="/projects?governorate=Aleppo"');
  });

  it("ignores an agency id that is none", async () => {
    await projectsPage({ agency: "x&governorate=1" });
    expect(api.listOffPlanProjects).toHaveBeenCalledWith(1, undefined, undefined);
  });
});
