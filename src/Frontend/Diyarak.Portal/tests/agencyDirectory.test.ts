import { describe, expect, it } from "vitest";
import { agencyDirectoryHref, agencyDirectoryQuery, publishedListingsText } from "@/lib/agencyDirectory";

describe("the directory of agencies", () => {
  it("reads its address and leaves out what it does not know", () => {
    expect(agencyDirectoryQuery({ page: "3", governorate: "Aleppo", q: " الأمل " })).toEqual({ page: 3, governorate: "Aleppo", search: "الأمل" });
    for (const page of ["0", "-1", "1.5", "x", "501"]) expect(agencyDirectoryQuery({ page }).page).toBe(1);
    expect(agencyDirectoryQuery({ governorate: "toString", q: "  " })).toEqual({ page: 1, governorate: undefined, search: undefined });
    expect(agencyDirectoryQuery({ q: "a".repeat(150) }).search).toHaveLength(100);
  });

  it("keeps the search and the governorate from page to page", () => {
    expect(agencyDirectoryHref({ page: 1 })).toBe("/agencies");
    expect(agencyDirectoryHref({ page: 2, governorate: "Homs", search: "a&b" })).toBe("/agencies?q=a%26b&governorate=Homs&page=2");
  });

  it.each([
    [0, "لا إعلانات منشورة الآن"],
    [1, "إعلان منشور"],
    [2, "إعلانان منشوران"],
    [10, "10 إعلانات منشورة"],
    [11, "11 إعلاناً منشوراً"],
    [100, "100 إعلان منشور"],
    [103, "103 إعلانات منشورة"],
  ])("says %i as %s", (count, text) => expect(publishedListingsText(count)).toBe(text));
});
