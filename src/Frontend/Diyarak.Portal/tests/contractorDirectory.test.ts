import { describe, expect, it, vi } from "vitest";
import { contractorDirectoryHref, contractorDirectoryQuery } from "@/lib/contractorDirectory";

vi.mock("server-only", () => ({}));

describe("the directory of contractors", () => {
  it("reads its address and leaves out what it does not know", () => {
    expect(contractorDirectoryQuery({ page: "3", governorate: "Aleppo", specialty: "Painting", q: " المزة " }))
      .toEqual({ page: 3, governorate: "Aleppo", specialty: "Painting", search: "المزة" });
    for (const page of ["0", "-1", "1.5", "x", "1001"]) expect(contractorDirectoryQuery({ page }).page).toBe(1);
    expect(contractorDirectoryQuery({ governorate: "toString", specialty: "Astrology", q: "  " })).toEqual({ page: 1 });
    expect(contractorDirectoryQuery({ q: "a".repeat(150) }).search).toHaveLength(100);
  });

  it("keeps the whole search from page to page", () => {
    expect(contractorDirectoryHref({ page: 1 })).toBe("/contractors");
    expect(contractorDirectoryHref({ page: 2, governorate: "Homs", specialty: "Tiling", search: "a&b" }))
      .toBe("/contractors?q=a%26b&specialty=Tiling&governorate=Homs&page=2");
  });

  it("gives each specialty of the site map a page of its own for search engines, but not searches", async () => {
    const { generateMetadata } = await import("@/app/contractors/(index)/page");
    const of = (params: Record<string, string>) => generateMetadata({ searchParams: Promise.resolve(params) });
    const painting = await of({ specialty: "Painting" });
    expect(painting.alternates?.canonical).toBe("/contractors?specialty=Painting");
    expect(painting.title).toBe("مقاولون في سوريا — دهان");
    expect(painting.robots).toBeUndefined();
    expect((await of({})).title).toBe("دليل المقاولين في سوريا");
    for (const params of [{ q: "نور" }, { page: "2" }] as Record<string, string>[]) expect((await of(params)).robots).toEqual({ index: false, follow: true });
  });
});
