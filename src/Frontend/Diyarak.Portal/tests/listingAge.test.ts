import { describe, expect, it } from "vitest";
import { listingAge } from "@/lib/listingAge";

describe("how old a listing is (ADR-0225)", () => {
  it("names both days, and the second only when it is another one in Damascus", () => {
    const publishedAt = "2026-11-03T09:00:00+00:00";
    expect(listingAge({ publishedAt, updatedAt: "2026-11-23T09:00:00+00:00" })).toMatch(/^نُشر في 3 \S+ \S*\s?2026 · آخر تحديث في 23 .*2026$/);
    expect(listingAge({ publishedAt, updatedAt: "2026-11-03T20:59:00+00:00" })).not.toContain("آخر تحديث");
    expect(listingAge({ publishedAt, updatedAt: "2026-11-03T21:00:00+00:00" })).toMatch(/آخر تحديث في 4 /);
  });

  it("says nothing that it does not know", () => {
    expect(listingAge({})).toBe("");
    expect(listingAge({ publishedAt: "soon" })).toBe("");
    expect(listingAge({ updatedAt: "2026-11-23T09:00:00+00:00" })).toMatch(/^آخر تحديث في 23 /);
  });
});
