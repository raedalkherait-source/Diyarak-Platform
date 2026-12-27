import { describe, expect, it, vi } from "vitest";

const contractorPages = vi.hoisted(() => [
  { items: [{ id: "11111111-1111-1111-1111-111111111111" }], hasMore: true },
  { items: [{ id: "22222222-2222-2222-2222-222222222222" }], hasMore: false },
]);

vi.mock("@/lib/api", () => ({
  searchListings: vi.fn(async () => null),
  listOffPlanProjects: vi.fn(async () => null),
  listAgencies: vi.fn(async () => null),
  listContractors: vi.fn(async (page: number) => contractorPages[page - 1] ?? null),
}));

describe("sitemap", () => {
  it("lists every published contractor page across directory pages", async () => {
    const { default: sitemap } = await import("@/app/sitemap");
    const paths = (await sitemap()).map((entry) => new URL(entry.url).pathname);
    expect(paths).toContain("/contractors/11111111-1111-1111-1111-111111111111");
    expect(paths).toContain("/contractors/22222222-2222-2222-2222-222222222222");
  });
});
