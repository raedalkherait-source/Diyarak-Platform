import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import { describe, expect, it } from "vitest";
import { ListingStatsPanel } from "@/components/ListingStatsPanel";
import { formatDays } from "@/lib/format";
import type { ListingStatistics } from "@/lib/statistics";

const panel = (...views: number[]) =>
  renderToStaticMarkup(
    createElement(ListingStatsPanel, {
      stats: {
        from: "2026-12-01",
        to: "2026-12-03",
        views: views.reduce((sum, value) => sum + value, 0),
        contactReveals: 0,
        favorites: 0,
        days: views.map((value, index) => ({ day: `2026-12-0${index + 1}`, views: value, contactReveals: 0 })),
      } as ListingStatistics,
    }),
  );

describe("a listing's statistics", () => {
  it("name the most views of a day, not the top of the chart's scale", () => {
    expect(panel(0, 3, 1)).toContain("أعلى قيمة: 3<");
  });

  it("leave out the empty chart of a new listing", () => {
    const html = panel(0, 0, 0);
    expect(html).not.toContain("<svg");
    expect(html).toContain("المشاهدات");
  });
});

describe("formatDays", () => {
  it("uses the plural that Arabic wants", () => {
    expect([1, 2, 7, 10, 30].map(formatDays)).toEqual(["يوم واحد", "يومان", "7 أيام", "10 أيام", "30 يوماً"]);
  });
});
