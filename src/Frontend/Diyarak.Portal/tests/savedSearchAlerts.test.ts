import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it, vi } from "vitest";

const api = vi.hoisted(() => ({ managementFetch: vi.fn() }));
vi.mock("server-only", () => ({}));
vi.mock("@/lib/managementApi", () => ({ managementFetch: api.managementFetch }));

const { default: SavedSearchesPage } = await import("@/app/my/searches/page");
const { saveSearch } = await import("@/app/my/actions");

const search = (alertsAvailable: boolean) => ({
  searchId: "042ecc0e-8025-4104-948b-3d89c06756ed", name: "عقارات في حلب", query: "governorate=Aleppo", createdAt: "2026-12-01T09:00:00Z",
  lastSeenAt: "2026-12-01T09:00:00Z", newListingCount: 2, newListingCountCapped: false, alertsEnabled: false, alertsAvailable,
});

describe("messages about a saved search (ADR-0253)", () => {
  it.each([true, false])("are offered only where the server sends them: %s", async (available) => {
    api.managementFetch.mockResolvedValue({ ok: true, value: { items: [search(available)] } });
    const html = renderToStaticMarkup(await SavedSearchesPage({ searchParams: Promise.resolve({}) }));
    expect(html).toContain("2 جديد");
    expect(html.includes("بالبريد")).toBe(available);

    api.managementFetch.mockResolvedValue({ ok: true, value: search(available) });
    expect((await saveSearch("governorate=Aleppo", "عقارات في حلب", {})).alertsFor).toBe(available ? search(true).searchId : undefined);
  });
});
