import { readFileSync } from "node:fs";
import { join } from "node:path";
import { describe, expect, it } from "vitest";

const css = readFileSync(join(__dirname, "..", "app", "globals.css"), "utf8");

// `.panel + .panel` stacks panels with a top margin. Inside a multi-column grid that margin pushes
// every card after the first down, so the first row is misaligned; these grids reset it.
const panelGrids = ["contact-grid", "tools-grid", "contractor-grid", "project-grid"];

describe("panels in grids", () => {
  it.each(panelGrids)("%s is a grid whose panels do not get the stacking margin", (grid) => {
    expect(css).toMatch(new RegExp(`\\.${grid} \\{[^}]*display: grid`));
    const reset = css.match(/:is\(([^)]*)\) > \.panel \{ margin-block-start: 0; \}/);
    expect(reset?.[1]).toContain(`.${grid}`);
    expect(css.indexOf(reset![0])).toBeGreaterThan(css.indexOf(".panel + .panel"));
  });
});
